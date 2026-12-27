namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Quem é a pessoa candidata e, para a banca que as vê, quem é cada pessoa do grupo familiar de quem se pede documento, com as respostas
/// que a avaliação leu. O CPF vem só com os dígitos.
/// </summary>
/// <param name="NomeCivil">O nome civil; nulo quando não foi informado.</param>
/// <param name="NomeSocial">O nome social; nulo quando a pessoa não o usa ou não o informou.</param>
/// <param name="Cpf">O CPF; nulo para a banca que não o vê ou quando não foi informado.</param>
/// <param name="Familiares">
/// O nome e o CPF de cada pessoa do grupo, pelo grupo e pela ocorrência. Os da própria pessoa candidata, quando é um dos membros, são os
/// que ela informou fora do grupo, pois o formulário não os pergunta de novo, com o nome social de quem o usa.
/// </param>
internal sealed record IdentificacaoNoCadastro(string? NomeCivil, string? NomeSocial, string? Cpf,
    IReadOnlyDictionary<(string Grupo, string OcorrenciaId), IdentificacaoDoFamiliar> Familiares)
{
    // A impressão padrão do registro levaria o nome aos logs.
    public override string ToString() => nameof(IdentificacaoNoCadastro);

    /// <param name="daEtapa">O que cabe à banca ver, com os campos que identificam as pessoas na versão que a chamada segue.</param>
    /// <param name="lido">As respostas lidas dos formulários enviados.</param>
    internal static IdentificacaoNoCadastro De(DadosQueAEtapaAnalisa daEtapa, PreenchimentoDoCandidato lido)
    {
        (string? nomeCivil, string? nomeSocial) = Nomes(lido.Respostas);
        string? cpf = daEtapa.MostraCpfEFamilia ? DigitosDoCpfDaPessoaCandidata(lido.Respostas) : null;
        return new(nomeCivil, nomeSocial, cpf, DosFamiliares(daEtapa, lido.Grupos, new(nomeSocial ?? nomeCivil, cpf)));
    }

    /// <summary>O nome civil e, para quem o usa, o nome social da pessoa candidata; nulo o que não foi informado.</summary>
    internal static (string? Civil, string? Social) Nomes(IReadOnlyDictionary<string, JsonElement> respostas) => (
        FormaDoItem.TextoOpcional(PreferenciaDoNome.NomeCivil(respostas)),
        PreferenciaDoNome.DesejaNomeSocial(respostas) ? FormaDoItem.TextoOpcional(PreferenciaDoNome.NomeSocial(respostas)) : null);

    /// <summary>O CPF que a pessoa candidata informou, só os dígitos; nulo quando não foi informado ou não é um CPF válido.</summary>
    internal static string? DigitosDoCpfDaPessoaCandidata(IReadOnlyDictionary<string, JsonElement> respostas) =>
        CpfNoCadastro.NoCampo(Texto(respostas, ConjuntoBasicoDaInscricao.Cpf));

    /// <summary>O CPF que a pessoa candidata informou, como «999.999.999-99»; nulo quando não foi informado ou não é um CPF válido.</summary>
    internal static string? CpfDaPessoaCandidata(IReadOnlyDictionary<string, JsonElement> respostas) =>
        CpfNoCadastro.ComoAparece(Texto(respostas, ConjuntoBasicoDaInscricao.Cpf));

    private static Dictionary<(string Grupo, string OcorrenciaId), IdentificacaoDoFamiliar> DosFamiliares(DadosQueAEtapaAnalisa daEtapa,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> respondidos, IdentificacaoDoFamiliar daCandidata) =>
        daEtapa.CamposDosFamiliares.Where(grupo => respondidos.ContainsKey(grupo.Key))
            .SelectMany(grupo => respondidos[grupo.Key].Select(pessoa => (Chave: (grupo.Key, pessoa.Id),
                Familiar: CandidatoComoMembro.EhDoCandidato(pessoa.Respostas) ? daCandidata : DoFamiliar(pessoa, grupo.Value))))
            .ToDictionary(static item => item.Chave, static item => item.Familiar);

    private static IdentificacaoDoFamiliar DoFamiliar(OcorrenciaDeGrupoInscricao pessoa, (string? Nome, string? Cpf) campos) => new(
        FormaDoItem.TextoOpcional(Texto(pessoa.Respostas, campos.Nome)), CpfNoCadastro.NoCampo(Texto(pessoa.Respostas, campos.Cpf)));

    private static string? Texto(IReadOnlyDictionary<string, JsonElement> respostas, string? dado) =>
        dado is not null && respostas.TryGetValue(dado, out JsonElement valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;
}

/// <param name="Nome">O nome; nulo quando não foi informado.</param>
/// <param name="Cpf">O CPF; nulo quando não foi informado.</param>
internal sealed record IdentificacaoDoFamiliar(string? Nome, string? Cpf)
{
    public override string ToString() => nameof(IdentificacaoDoFamiliar);
}
