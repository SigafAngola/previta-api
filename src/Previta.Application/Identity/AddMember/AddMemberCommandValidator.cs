namespace Previta.Application.Identity.AddMember;

internal sealed class AddMemberCommandValidator(AuthOptions options) : MemberRegistrationValidator<AddMemberCommand>(options);
