# EA
# :()

## Student / faculty checkout

Checkout uses the existing Supabase browser client and the signed-in customer's
session. The database checks availability and current menu prices, then creates
a pending order, its items, and one simulated payment in a single transaction.
The existing row-level security policies apply to all three inserts.

### Set up Supabase

Run [checkout.sql](supabase/checkout.sql) in the Supabase SQL Editor. It adds
the `checkout_cart` function using the existing tables and policies.
The function writes `Simulated` as the payment method and `Paid` as the
payment status. If your database has check constraints on those text fields,
confirm those values before deploying:

```sql
select conname, pg_get_constraintdef(oid) as definition
from pg_constraint
where conrelid = 'public.payments'::regclass
  and contype = 'c';
```

Order items store the product name and unit price at checkout. The optional
`subtotal` column is left to its database definition. The line total can
also be calculated from `quantity * unit_price`.

If the connection drops during checkout, keep the cart page open and use
**Retry checkout**. It reuses the same order ID, so a committed order can be
confirmed without creating a second order.

### Verify checkout

1. Start the static site with `npm install` and `npm run dev`. Sign in as
   Student / Faculty.
2. Add two available products, including multiple units of one product, and
   check out. Confirm the cart clears and displays the order ID.
3. In Supabase, verify the ID links the pending order, both item rows, and
   exactly one simulated payment. Check the quantities and matching totals.
4. Add a product, then make it unavailable in the staff UI before checking
   out. Confirm checkout reports the issue, keeps the cart, and creates no
   order. Restore the product's availability after the check.
