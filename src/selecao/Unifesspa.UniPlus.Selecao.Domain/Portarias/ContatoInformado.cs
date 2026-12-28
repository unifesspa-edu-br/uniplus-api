namespace Unifesspa.UniPlus.Selecao.Domain.Portarias;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Telefone e e-mail de contato já conferidos. A conferência devolve as duas recusas juntas.</summary>
public sealed record ContatoInformado
{
    public Telefone Telefone { get; }
    public Email Email { get; }

    private ContatoInformado(Telefone telefone, Email email)
    {
        Telefone = telefone;
        Email = email;
    }

    public static Result<ContatoInformado> Criar(string? telefone, string? email)
    {
        Result<Telefone> telefoneConferido = Telefone.Criar(telefone);
        Result<Email> emailConferido = Email.Criar(email);
        List<FieldError> erros = [];
        if (telefoneConferido.IsFailure) erros.Add(new("telefone", PortariaErrors.TelefoneInvalido()));
        if (emailConferido.IsFailure) erros.Add(new("email", PortariaErrors.EmailDeContatoInvalido()));
        return erros.Count > 0
            ? Result<ContatoInformado>.ValidationFailure(erros)
            : Result<ContatoInformado>.Success(new ContatoInformado(telefoneConferido.Value!, emailConferido.Value!));
    }
}
