Identity platform should use postgresql.
For local development local postgres can be used with default username/password.

Database should be called QPI as for Quorum Platfrom Identity.

Api should be build via .NET ASP.NET Core and EntityFrameworkCore.

Application should handle user registration, authentication, authorization, refresh token, setup for permission matrix (which should be also editable later on) and tenant management.

Users will have many-to-many relationship with tenants, it means that 1 user can be member of multiple tenants, and multiple tenants can be used by multiple users.

The project structure should follow modular monolithic DDD architecture but not like academic one. Just use vertical slice of domains and insode of those slices use horizontal slices for .Services, .Contracts, .DataAccess, .Client etc.


