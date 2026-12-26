# shipping-service

Chooses the box and the day of departure of every confirmed order, prints the label and tells the warehouse.

The rules are in `ParcelPlanner.cs`. The carrier reports what happens to a parcel by calling `CarrierWebhook.cs`.
