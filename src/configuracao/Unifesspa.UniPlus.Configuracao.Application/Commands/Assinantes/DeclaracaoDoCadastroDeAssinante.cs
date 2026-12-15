namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O que a pessoa que cadastra declarou, já como valores do domínio, e as recusas de todos os campos juntas, na ordem
/// das famílias: identidade (nome, CPF) e contato (e-mail, telefone). A regra do nome é a do agregado.
/// </summary>
internal sealed record DeclaracaoDoCadastroDeAssinante(Cpf? Cpf, Email? Email, Telefone? Telefone, IReadOnlyList<FieldError> Recusas)
{
    public static DeclaracaoDoCadastroDeAssinante Conferir(string? nome, string? cpf, string? email, string? telefone)
    {
        Result<Cpf> cpfConferido = Cpf.Criar(cpf);
        Result<Email> emailConferido = Email.Criar(email);
        Result<Telefone> telefoneConferido = Telefone.Criar(telefone);
        FieldError[] recusas =
        [
            .. new[] { PessoaCadastradaParaAssinar.RecusaDoNomeInformado(nome) }.OfType<FieldError>(),
            .. NoCampo("cpf", cpfConferido.Errors),
            .. NoCampo("email", emailConferido.Errors),
            .. NoCampo("telefone", telefoneConferido.Errors),
        ];

        return new(cpfConferido.Value, emailConferido.Value, telefoneConferido.Value, recusas);
    }

    /// <summary>Na alteração, o campo omitido (nulo) conserva o valor atual e só os informados são conferidos.</summary>
    public static DeclaracaoDoCadastroDeAssinante ConferirAlteracao(string? nome, string? email, string? telefone)
    {
        Result<Email>? emailConferido = email is null ? null : Email.Criar(email);
        Result<Telefone>? telefoneConferido = telefone is null ? null : Telefone.Criar(telefone);
        FieldError[] recusas =
        [
            .. nome is null ? [] : new[] { PessoaCadastradaParaAssinar.RecusaDoNomeInformado(nome) }.OfType<FieldError>(),
            .. NoCampo("email", emailConferido?.Errors ?? []),
            .. NoCampo("telefone", telefoneConferido?.Errors ?? []),
        ];

        return new(null, emailConferido?.Value, telefoneConferido?.Value, recusas);
    }

    private static IEnumerable<FieldError> NoCampo(string campo, IReadOnlyList<FieldError> recusas) =>
        recusas.Select(recusa => recusa with { Field = campo });
}
