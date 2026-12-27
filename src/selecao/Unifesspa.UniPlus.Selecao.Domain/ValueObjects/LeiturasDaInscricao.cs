namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>A identidade e a conta da inscrição, sem ler seu conteúdo.</summary>
public sealed record DonoDaInscricao(Guid InscricaoId, string ContaId);

/// <summary>Os dados da inscrição necessários à lista do dono, sem as respostas.</summary>
public sealed record InscricaoNaListaDoDono(Guid Id, Guid ProcessoSeletivoId, EstadoDaInscricao Estado, Guid VersaoFormularioId, OpcoesDeCursoDaInscricao Opcoes);

/// <summary>
/// O vínculo de uma inscrição com o processo e com a versão fixada, lido sem decifrar CPF nem respostas: serve a quem só
/// precisa saber a que processo e versão a inscrição pertence, e se ela já foi enviada.
/// </summary>
public sealed record VinculoDaInscricao(
    Guid Id,
    Guid ProcessoSeletivoId,
    SituacaoInscricao Situacao,
    Guid VersaoFormularioId,
    Guid? OfertaCursoId,
    Guid? OfertaCursoSegundaOpcaoId)
{
    /// <summary>A mesma recusa da inscrição cancelada, para quem só leu o vínculo.</summary>
    public DomainError? ConferirNaoCancelada() => EstadoDaInscricao.RecusaDaCancelada(Situacao);
}

/// <summary>
/// O mínimo de uma inscrição enviada para quem opera o processo: identidade, número, situação, versão do formulário, cursos escolhidos, nome e o
/// CPF — que só se decifra para ser mascarado —, sem as demais respostas. O nome e o CPF só são lidos quando a listagem pede;
/// sem o pedido ficam nulos.
/// </summary>
public sealed record ResumoDaInscricaoDoProcesso(
    Guid Id,
    string? NumeroInscricao,
    SituacaoInscricao Situacao,
    Guid VersaoFormularioId,
    Guid? OfertaCursoId,
    Guid? OfertaCursoSegundaOpcaoId,
    string? Nome,
    Cpf? Cpf,
    DateTimeOffset? EnviadaEm)
{
    /// <summary>A oferta que a inscrição indica para a lista de espera; nula quando não indica.</summary>
    public Guid? OfertaCursoListaDeEsperaId { get; init; }
}

/// <summary>
/// Dados pessoais lidos pela listagem e versões autorizadas para a leitura do nome; null não restringe versões.
/// </summary>
public sealed record DadosPessoaisLidosNaListagem(bool Nome, bool Cpf, IReadOnlyCollection<Guid>? VersoesDoNome = null);

/// <summary>
/// A resposta cifrada de um campo identificador, localizada sem decifrar: a identidade da linha.
/// </summary>
/// <param name="RespostaId">A linha da resposta cifrada.</param>
public sealed record RespostaIdentificadora(Guid RespostaId);
