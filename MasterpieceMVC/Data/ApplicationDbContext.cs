using MasterpieceMVC.Models.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Data
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : IdentityDbContext<ApplicationUser>(options)
    {
        // Users / families
        public DbSet<Family> Families => Set<Family>();
        public DbSet<FamilyMember> FamilyMembers => Set<FamilyMember>();
        public DbSet<FamilyInvitation> FamilyInvitations => Set<FamilyInvitation>();
        public DbSet<BillingTransfer> BillingTransfers => Set<BillingTransfer>();
        public DbSet<AppSetting> AppSettings => Set<AppSetting>();
        public DbSet<Plan> Plans => Set<Plan>();
        public DbSet<Subscription> Subscriptions => Set<Subscription>();
        public DbSet<Payment> Payments => Set<Payment>();
        public DbSet<PaymentAttempt> PaymentAttempts => Set<PaymentAttempt>();
        public DbSet<PayoutStatement> PayoutStatements => Set<PayoutStatement>();
        public DbSet<TeamMessage> TeamMessages => Set<TeamMessage>();
        public DbSet<Notification> Notifications => Set<Notification>();

        // Children
        public DbSet<Child> Children => Set<Child>();
        public DbSet<ChildSupportArea> ChildSupportAreas => Set<ChildSupportArea>();
        public DbSet<ChildDiagnosis> ChildDiagnoses => Set<ChildDiagnosis>();
        public DbSet<Observation> Observations => Set<Observation>();
        public DbSet<NoteReply> NoteReplies => Set<NoteReply>();
        public DbSet<ConcernCheck> ConcernChecks => Set<ConcernCheck>();
        public DbSet<GrowthMeasurement> GrowthMeasurements => Set<GrowthMeasurement>();
        public DbSet<HealthNote> HealthNotes => Set<HealthNote>();
        public DbSet<Vaccine> Vaccines => Set<Vaccine>();
        public DbSet<ChildVaccination> ChildVaccinations => Set<ChildVaccination>();
        public DbSet<Milestone> Milestones => Set<Milestone>();
        public DbSet<ChildMilestone> ChildMilestones => Set<ChildMilestone>();
        public DbSet<Activity> Activities => Set<Activity>();
        public DbSet<ChildActivity> ChildActivities => Set<ChildActivity>();
        public DbSet<AlbumPhoto> AlbumPhotos => Set<AlbumPhoto>();

        // Specialists
        public DbSet<Specialty> Specialties => Set<Specialty>();
        public DbSet<SupportArea> SupportAreas => Set<SupportArea>();
        public DbSet<Specialist> Specialists => Set<Specialist>();
        public DbSet<SpecialistSupportArea> SpecialistSupportAreas => Set<SpecialistSupportArea>();
        public DbSet<SpecialistLanguage> SpecialistLanguages => Set<SpecialistLanguage>();
        public DbSet<SpecialistCredential> SpecialistCredentials => Set<SpecialistCredential>();
        public DbSet<SpecialistPost> SpecialistPosts => Set<SpecialistPost>();
        public DbSet<PostComment> PostComments => Set<PostComment>();
        public DbSet<PostReaction> PostReactions => Set<PostReaction>();
        public DbSet<SpecialistDayNote> SpecialistDayNotes => Set<SpecialistDayNote>();
        public DbSet<SpecialistAvailability> SpecialistAvailabilities => Set<SpecialistAvailability>();
        public DbSet<CareConnection> CareConnections => Set<CareConnection>();

        // Bookings / reports
        public DbSet<Booking> Bookings => Set<Booking>();
        public DbSet<Review> Reviews => Set<Review>();
        public DbSet<SessionNote> SessionNotes => Set<SessionNote>();
        public DbSet<Report> Reports => Set<Report>();
        public DbSet<ReportRecommendation> ReportRecommendations => Set<ReportRecommendation>();
        public DbSet<ReportFollowUp> ReportFollowUps => Set<ReportFollowUp>();
        public DbSet<FollowUpResponse> FollowUpResponses => Set<FollowUpResponse>();

        // Messaging / support / AI / admin
        public DbSet<Conversation> Conversations => Set<Conversation>();
        public DbSet<Message> Messages => Set<Message>();
        public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
        public DbSet<TicketMessage> TicketMessages => Set<TicketMessage>();
        public DbSet<AiChatMessage> AiChatMessages => Set<AiChatMessage>();
        public DbSet<AiKnowledgeEntry> AiKnowledgeEntries => Set<AiKnowledgeEntry>();
        public DbSet<AiSafetyRule> AiSafetyRules => Set<AiSafetyRule>();
        public DbSet<AdminAction> AdminActions => Set<AdminAction>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Composite keys (junction tables from the ERD)
            builder.Entity<SpecialistSupportArea>().HasKey(x => new { x.SpecialistId, x.SupportAreaId });
            builder.Entity<ChildSupportArea>().HasKey(x => new { x.ChildId, x.SupportAreaId });
            builder.Entity<SpecialistLanguage>().HasKey(x => new { x.SpecialistId, x.Language });

            // One-to-one relations
            builder.Entity<Specialist>().HasIndex(x => x.UserId).IsUnique();
            builder.Entity<Review>().HasIndex(x => x.BookingId).IsUnique();
            builder.Entity<SessionNote>().HasIndex(x => x.BookingId).IsUnique();
            builder.Entity<Report>().HasIndex(x => x.BookingId).IsUnique();

            // Lookup values that must be unique
            builder.Entity<SupportArea>().HasIndex(x => x.AreaKey).IsUnique();
            builder.Entity<Child>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<FamilyInvitation>().HasIndex(x => x.Token).IsUnique();
            builder.Entity<FamilyInvitation>().HasIndex(x => x.Email);
            builder.Entity<BillingTransfer>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<Specialist>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<SpecialistPost>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<PostComment>().HasIndex(x => x.ClientId).IsUnique();
            // One like, save or report from each account; for the post itself CommentId is empty, and that counts too.
            builder.Entity<PostReaction>().HasIndex(x => new { x.PostId, x.CommentId, x.UserId, x.Kind }).IsUnique().HasFilter(null);
            builder.Entity<Booking>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<HealthNote>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<GrowthMeasurement>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<ChildVaccination>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<Observation>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<NoteReply>().HasIndex(x => new { x.ObservationId, x.Language }).IsUnique();
            builder.Entity<ChildActivity>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<AlbumPhoto>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<Milestone>().HasIndex(x => x.MilestoneKey).IsUnique();
            builder.Entity<Activity>().HasIndex(x => x.ActivityKey).IsUnique();
            builder.Entity<Vaccine>().HasIndex(x => x.ScheduleKey).IsUnique();
            builder.Entity<ReportFollowUp>().HasIndex(x => x.ReportId).IsUnique();
            builder.Entity<ChildMilestone>().HasIndex(x => new { x.ChildId, x.MilestoneId }).IsUnique();
            // One live appointment per specialist time slot (cancelled ones free the slot).
            builder.Entity<Booking>().HasIndex(x => new { x.SpecialistId, x.SessionDate, x.SessionTime })
                .IsUnique().HasFilter("[Status] <> N'cancelled'");
            builder.Entity<Specialty>().HasIndex(x => x.SpecialtyKey).IsUnique();
            builder.Entity<Vaccine>().HasIndex(x => new { x.ScheduleKey, x.DoseNumber }).IsUnique();

            // Messaging: one thread and one follow-up connection per child and specialist.
            builder.Entity<Conversation>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<Conversation>().HasIndex(x => new { x.ChildId, x.SpecialistId }).IsUnique();
            builder.Entity<CareConnection>().HasIndex(x => new { x.ChildId, x.SpecialistId }).IsUnique();
            builder.Entity<Message>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<Notification>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<AiChatMessage>().HasIndex(x => x.ClientId).IsUnique();

            // Support and the admin's AI governance lists (day 7b).
            builder.Entity<SupportTicket>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<AiKnowledgeEntry>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<AiSafetyRule>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<PaymentAttempt>().HasIndex(x => x.MessageId).IsUnique().HasFilter("[MessageId] IS NOT NULL");
            builder.Entity<PaymentAttempt>().HasIndex(x => x.EndToEnd).IsUnique();

            // One transfer a month for each specialist, and each message once.
            builder.Entity<PayoutStatement>().HasIndex(x => new { x.SpecialistId, x.Month }).IsUnique();
            builder.Entity<PayoutStatement>().HasIndex(x => x.ClientId).IsUnique();
            builder.Entity<TeamMessage>().HasIndex(x => x.ClientId).IsUnique();

            // SQL Server rejects multiple cascade paths (e.g. Booking -> Child and Booking -> User).
            // Our tables use Restrict; Identity's own tables keep their cascade rules.
            foreach (var fk in builder.Model.GetEntityTypes()
                         .Where(t => t.ClrType.Namespace == typeof(Child).Namespace && t.ClrType != typeof(ApplicationUser))
                         .SelectMany(t => t.GetForeignKeys()))
            {
                fk.DeleteBehavior = DeleteBehavior.Restrict;
            }

            // One note on a day of the specialist's calendar; it goes with the account.
            builder.Entity<SpecialistDayNote>().HasIndex(x => new { x.SpecialistId, x.Day }).IsUnique();
            builder.Entity<SpecialistDayNote>().HasOne(x => x.Specialist).WithMany().HasForeignKey(x => x.SpecialistId).OnDelete(DeleteBehavior.Cascade);

            // Rafiq's answer has no meaning without its note, and stays when an activity leaves the library.
            builder.Entity<NoteReply>().HasOne(x => x.Observation).WithMany().HasForeignKey(x => x.ObservationId).OnDelete(DeleteBehavior.Cascade);
            builder.Entity<NoteReply>().HasOne(x => x.Activity).WithMany().HasForeignKey(x => x.ActivityId).OnDelete(DeleteBehavior.SetNull);
        }
    }
}
