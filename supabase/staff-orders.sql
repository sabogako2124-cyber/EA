begin;

create or replace function public.staff_order_customer_names(p_order_ids uuid[])
returns table (order_id uuid, full_name text)
language plpgsql
stable
security definer
set search_path = ''
as $$
begin
    if auth.uid() is null or public.is_staff() is not true then
        raise exception 'Only staff can view order customer names.';
    end if;

    return query
    select ord.order_id, customer.full_name
    from public.orders as ord
    join public.users as customer on customer.user_id = ord.user_id
    where ord.order_id = any(p_order_ids);
end;
$$;

create or replace function public.staff_update_order_status(
    p_order_id uuid, p_expected_status text, p_next_status text
)
returns void
language plpgsql
security definer
set search_path = ''
as $$
begin
    if auth.uid() is null or public.is_staff() is not true then
        raise exception 'Only staff can update order status.';
    end if;

    if (
        (p_expected_status = 'Pending' and p_next_status = 'Preparing')
        or (p_expected_status = 'Preparing' and p_next_status = 'Ready')
        or (p_expected_status = 'Ready' and p_next_status = 'Completed')
        or (p_expected_status in ('Pending', 'Preparing', 'Ready') and p_next_status = 'Cancelled')
    ) is not true then
        raise exception 'This order status change is not allowed.';
    end if;

    update public.orders
    set order_status = p_next_status, updated_at = now()
    where order_id = p_order_id and order_status = p_expected_status;

    if not found then
        raise exception 'This order changed or was removed. Check its current status and try again.';
    end if;
end;
$$;

revoke execute on function public.staff_order_customer_names(uuid[]) from public, anon;
revoke execute on function public.staff_update_order_status(uuid, text, text) from public, anon;
grant execute on function public.staff_order_customer_names(uuid[]) to authenticated;
grant execute on function public.staff_update_order_status(uuid, text, text) to authenticated;

notify pgrst, 'reload schema';

commit;
