namespace Penloop.Domain.Enums;

// The names match the ENUM values in Database/schema.sql in snake_case (SecurityEngineer = security_engineer),
// and the API sends the same snake_case values. The order matters too: MySQL sorts an ENUM by position.

public enum Severity { Critical, High, Medium, Low }

public enum VerificationStatus { Pending, Verified, Failed }

public enum TestLevel { Passive, Standard, Aggressive }

public enum ScanCadence { OneTime, Weekly, Monthly }

public enum ScanStatus { Queued, Running, Completed, Cancelled, Failed }

public enum FindingLifecycleState { New, StillOpen, Regression, VerifiedClean }

public enum UserRole { Owner, Admin, SecurityEngineer, Viewer }

public enum PlanTier { Basic, Advanced, ExpertHybrid }

public enum BillingCycle { Monthly, Annual }

public enum InvitationStatus { Pending, Accepted, Expired }

public enum ExpertReviewStatus { Submitted, InReview, Completed }
