-- PenLoop, phase 9: the tables this phase adds (SQL Server 2022).
-- Run the phases in order. For the real database use the EF Core migrations, not this file.

CREATE UNIQUE INDEX [UX_methodology_versions_one_draft] ON [methodology_versions] ([Status]) WHERE [Status] = 'Draft';
