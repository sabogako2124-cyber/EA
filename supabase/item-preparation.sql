BEGIN;
ALTER TABLE public.order_items
ADD COLUMN IF NOT EXISTS is_prepared boolean NOT NULL DEFAULT false;

-- Preserve historical orders that already reached Ready or Completed.
UPDATE public.order_items AS i
SET is_prepared = true
FROM public.orders AS o
WHERE o.order_id = i.order_id
  AND o.order_status IN ('Ready', 'Completed');

CREATE OR REPLACE FUNCTION public.staff_set_item_prepared(
    p_order_item_id uuid, p_is_prepared boolean
)
RETURNS void
LANGUAGE plpgsql SECURITY DEFINER SET search_path TO ''
AS $$
DECLARE
    v_order_id uuid;
    v_status text;
BEGIN
    IF auth.uid() IS NULL OR public.is_staff() IS NOT TRUE THEN
        RAISE EXCEPTION 'Only staff can update item preparation.';
    END IF;
    IF p_is_prepared IS NULL THEN
        RAISE EXCEPTION 'Invalid preparation status.';
    END IF;
    SELECT order_id INTO STRICT v_order_id FROM public.order_items
    WHERE order_item_id = p_order_item_id;
    SELECT order_status INTO STRICT v_status FROM public.orders
    WHERE order_id = v_order_id FOR UPDATE;
    IF v_status <> 'Preparing' THEN
        RAISE EXCEPTION 'Only preparing orders can have items updated.';
    END IF;
    UPDATE public.order_items SET is_prepared = p_is_prepared
    WHERE order_item_id = p_order_item_id AND order_id = v_order_id;
    IF NOT FOUND THEN RAISE EXCEPTION 'Order item not found.'; END IF;
END;
$$;
REVOKE ALL ON FUNCTION public.staff_set_item_prepared(uuid, boolean) FROM PUBLIC, anon;
GRANT EXECUTE ON FUNCTION public.staff_set_item_prepared(uuid, boolean) TO authenticated;

-- Enforce the same rule in the database, retaining the existing status RPC.
CREATE OR REPLACE FUNCTION public.require_prepared_order_items()
RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path TO ''
AS $$
BEGIN
    IF NEW.order_status = 'Ready' AND OLD.order_status IS DISTINCT FROM 'Ready' THEN
        IF NOT EXISTS (SELECT 1 FROM public.order_items WHERE order_id = NEW.order_id)
           OR EXISTS (SELECT 1 FROM public.order_items WHERE order_id = NEW.order_id AND is_prepared IS NOT TRUE) THEN
            RAISE EXCEPTION 'Prepare all items before marking the order ready.';
        END IF;
        IF NOT EXISTS (SELECT 1 FROM public.payments WHERE order_id = NEW.order_id AND payment_status = 'Paid') THEN
            RAISE EXCEPTION 'Payment must be confirmed before marking the order ready.';
        END IF;
    END IF;
    RETURN NEW;
END;
$$;
DROP TRIGGER IF EXISTS trg_require_prepared_order_items ON public.orders;
CREATE TRIGGER trg_require_prepared_order_items BEFORE UPDATE OF order_status ON public.orders
FOR EACH ROW EXECUTE FUNCTION public.require_prepared_order_items();
REVOKE ALL ON FUNCTION public.require_prepared_order_items() FROM PUBLIC, anon, authenticated;
REVOKE UPDATE ON public.order_items FROM PUBLIC, anon, authenticated;
NOTIFY pgrst, 'reload schema';
COMMIT;
