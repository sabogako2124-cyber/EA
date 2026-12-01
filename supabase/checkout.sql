    begin;

    create or replace function public.checkout_cart(
        p_order_id uuid, p_items jsonb, p_expected_total numeric, p_payment_method text
    )
    returns jsonb
    language plpgsql
    security invoker
    set search_path = ''
    as $$
    declare
        customer_id public.orders.user_id%type := auth.uid();
        priced_items jsonb;
        order_total numeric;
        receipt jsonb;
    begin
        if customer_id is null or not exists (
            select 1 from public.users
            where user_id = customer_id and role = 'Student / Faculty'
        ) then
            raise exception 'Sign in as a student or faculty member to check out.';
        end if;

        if p_order_id is null then
            raise exception 'The checkout request is missing its order ID.';
        end if;

        if p_payment_method is null or p_payment_method not in ('Cash', 'GCash', 'Maya', 'GoTyme') then
            raise exception 'Select a supported payment method.';
        end if;

        -- Serialize retries for the same order. A committed retry returns the receipt.
        perform pg_advisory_xact_lock(hashtextextended(p_order_id::text, 0));
    if not exists (
        select 1
        from public.orders as existing_order
        join public.payments as payment
            on payment.order_id = existing_order.order_id
        where existing_order.order_id = p_order_id
            and existing_order.user_id = customer_id
    ) then


            if jsonb_typeof(p_items) is distinct from 'array' then
                raise exception 'Your cart is empty or invalid.';
            end if;

            if jsonb_array_length(p_items) = 0 then
                raise exception 'Your cart is empty.';
            end if;

            if exists (
                select 1
                from jsonb_populate_recordset(null::public.order_items, p_items) as item
                group by item.product_id
                having item.product_id is null
                    or count(*) > 1
                    or bool_or(item.quantity is null or item.quantity <= 0)
            ) then
                raise exception 'Your cart contains an invalid product or quantity.';
            end if;

            -- Capture the current price and quantity for each available product once.
            select jsonb_agg(jsonb_build_object(
                'product_id', product.product_id,
                'product_name', product.product_name,
                'quantity', item.quantity,
                'unit_price', round(product.price::numeric, 2)
            )), sum(round(product.price::numeric, 2) * item.quantity)
            into priced_items, order_total
            from jsonb_populate_recordset(null::public.order_items, p_items) as item
            join public.products as product on product.product_id = item.product_id
            where product.is_available and product.price >= 0;

            if priced_items is null or jsonb_array_length(priced_items) <> jsonb_array_length(p_items) then
                raise exception 'A product is unavailable. Remove it from your cart and try again.';
            end if;

            if order_total is distinct from p_expected_total then
                raise exception 'The menu total changed. Refresh the menu and rebuild your cart to see the current prices.';
            end if;

            insert into public.orders (order_id, user_id, order_status, total_amount, created_at, updated_at)
            values (p_order_id, customer_id, 'Pending', order_total, now(), now());

    insert into public.order_items (
        order_item_id,
        order_id,
        product_id,
        product_name,
        quantity,
        unit_price,
        subtotal,
        item_status
    )
        select
        gen_random_uuid(),
        p_order_id,
        item.product_id,
        item.product_name,
        item.quantity,
        item.unit_price,
        item.unit_price * item.quantity,
        'Pending'
    from jsonb_populate_recordset(null::public.order_items, priced_items) as item;

        insert into public.payments (
        payment_id,
        order_id,
        payment_method,
        payment_status,
        amount,
        paid_at,
        created_at,
        is_simulated
    )
    values (
        gen_random_uuid(),
        p_order_id,
        p_payment_method,
        'Pending',
        order_total,
        NULL,
        now(),
        false
    );
        end if;

        select jsonb_build_object(
            'order_id', ord.order_id,
            'order_status', ord.order_status,
            'total_amount', ord.total_amount,
            'created_at', ord.created_at,
            'payment_method', payment.payment_method,
            'items', coalesce((
                select jsonb_agg(jsonb_build_object(
                    'product_name', item.product_name,
                    'quantity', item.quantity,
                    'unit_price', item.unit_price
                ) order by item.order_item_id)
                from public.order_items as item where item.order_id = ord.order_id
            ), '[]'::jsonb)
        ) into strict receipt
        from public.orders as ord
        join public.payments as payment on payment.order_id = ord.order_id
        where ord.order_id = p_order_id and ord.user_id = auth.uid();

        return receipt;
    end;
    $$;

    revoke execute on function public.checkout_cart(uuid, jsonb, numeric, text) from public, anon;
    grant execute on function public.checkout_cart(uuid, jsonb, numeric, text) to authenticated;

    -- Preserve the original checkout contract for older pages.
    create or replace function public.checkout_cart(
        p_order_id uuid, p_items jsonb, p_expected_total numeric
    )
    returns jsonb
    language sql
    security invoker
    set search_path = ''
    as $$
        select jsonb_build_object(
            'order_id', public.checkout_cart(p_order_id, p_items, p_expected_total, 'Cash')->'order_id'
        );
    $$;

    revoke execute on function public.checkout_cart(uuid, jsonb, numeric) from public, anon;
    grant execute on function public.checkout_cart(uuid, jsonb, numeric) to authenticated;

    notify pgrst, 'reload schema';

    commit;
