# orders-api

Keeps the orders of the plant shop, from the basket to the delivery. C# and ASP.NET Core, with the data in PostgreSQL.

- `POST /orders` creates an order in the Draft state.
- `POST /orders/{id}/confirm` is called by the payment service when the money arrives.
- `POST /orders/{id}/ship` is called by the warehouse, with the tracking number.
- `POST /orders/{id}/cancel` is called by the shop.

A call that breaks a rule of the order gets 409 Conflict, with the reason in the body.
