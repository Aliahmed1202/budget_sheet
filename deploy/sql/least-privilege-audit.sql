-- Least-Privilege Audit Trail Enforcement (BR-24)
-- Run with a privileged DBA account after EF Core migrations have created dbo.AuditEvents.
-- Replace [HammerBudgetAppUser] with the least-privilege application SQL login/user.

GRANT SELECT, INSERT ON OBJECT::dbo.AuditEvents TO [HammerBudgetAppUser];
DENY UPDATE, DELETE, ALTER ON OBJECT::dbo.AuditEvents TO [HammerBudgetAppUser];
GO
