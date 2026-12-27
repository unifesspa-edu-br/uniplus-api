namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.ComponentModel;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Um julgamento de recurso na lista da banca que o julga. Não traz CPF, texto do recurso, notas, proposta nem votos.
/// </summary>
/// <param name="Id">O identificador do julgamento.</param>
/// <param name="NumeroInscricao">O número da inscrição de quem recorreu.</param>
/// <param name="Nome">O nome de exibição de quem recorreu, o social quando a pessoa o prefere; ausente quando a inscrição não tem nome.</param>
/// <param name="AnaliseContestada">A análise contestada e a chamada dela.</param>
/// <param name="Decisao">A decisão contestada.</param>
/// <param name="EncaminhadoEm">Quando o julgamento foi encaminhado à banca.</param>
/// <param name="FimDoPrazoDeRecurso">O fim do prazo de recurso; com vários recursos no julgamento, o que termina por último.</param>
/// <param name="Situacao">Se o julgamento aguarda o fim do prazo, está pronto para a banca ou já foi decidido.</param>
/// <param name="DecididoPorUmaPessoa">Se uma só pessoa decide o recurso, sem votação.</param>
public sealed record JulgamentoDeRecursoDaBancaDto(
    Guid Id,
    string NumeroInscricao,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Nome,
    AnaliseContestadaDto AnaliseContestada,
    DecisaoContestadaDto Decisao,
    DateTimeOffset EncaminhadoEm,
    DateTimeOffset FimDoPrazoDeRecurso,
    CodigoComRotulo<SituacaoDoJulgamento> Situacao,
    bool DecididoPorUmaPessoa)
{
    /// <summary>Com quem está o recurso onde uma só pessoa decide.</summary>
    [Description("Com quem está o recurso onde uma só pessoa decide; nulo onde a banca vota.")]
    public AtribuicaoDoJulgamentoNaListaDto? Atribuicao { get; init; }

    // A impressão padrão do registro levaria o número e o nome aos logs.
    public override string ToString() => nameof(JulgamentoDeRecursoDaBancaDto);
}

/// <summary>Com quem está o recurso, sem dizer o nome da outra pessoa.</summary>
public sealed record AtribuicaoDoJulgamentoNaListaDto(CodigoComRotulo<SituacaoDaAtribuicaoDoRecurso> Situacao);
