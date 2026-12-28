namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;

/// <summary>Quem escolhe a banca do recurso, conforme o modo de distribuição da análise.</summary>
public enum QuemEscolheABancaDoRecurso
{
    [CodigoDeContrato("SISTEMA", "Sistema")]
    Sistema,
    [CodigoDeContrato("UNIDADE", "Unidade")]
    Unidade,
}

/// <summary>Um recurso que espera o encaminhamento a uma banca.</summary>
public sealed record RecursoSemBancaDto
{
    public required Guid ProcessoId { get; init; }
    public required Guid JulgamentoId { get; init; }
    public required string NumeroInscricao { get; init; }

    /// <summary>O nome de exibição, o social quando a pessoa o prefere; ausente quando a inscrição não tem nome.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Nome { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ModalidadeNaAnaliseDto? Modalidade { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ChamadaDaConvocacaoDto? Chamada { get; init; }

    /// <summary>Quando a pessoa apresentou o primeiro dos recursos contra a mesma decisão.</summary>
    public required DateTimeOffset RecebidoEm { get; init; }
    public required ContestacaoDoRecursoDto Contestado { get; init; }

    /// <summary>Ausente quando o recurso ainda não tem banca definida; nesse caso, também não há ação.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CodigoComRotulo<QuemEscolheABancaDoRecurso>? QuemEscolheABanca { get; init; }

    /// <summary>O que a unidade pode fazer agora: <c>ENCAMINHAR</c>, <c>INDICAR_BANCA</c>, as duas ou nenhuma.</summary>
    public required IReadOnlyList<string> Acoes { get; init; }

    /// <summary>A banca que deu o parecer contestado; só na análise sem banca de recurso própria.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BancaDoRecursoDto? BancaDoParecer { get; init; }
    public required IReadOnlyList<BancaParaORecursoDto> Bancas { get; init; }

    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(RecursoSemBancaDto);
}

/// <summary>Uma banca ligada à decisão contestada.</summary>
public sealed record BancaDoRecursoDto(Guid BancaId, int Numero,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Nome);

/// <summary>Uma banca e sua disponibilidade para receber o recurso.</summary>
public sealed record BancaParaORecursoDto(Guid BancaId, int Numero,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Nome, bool PodeReceber,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<PeriodoDeTrabalhoDaBancaDto>? PeriodosDeTrabalho);

/// <summary>A fase ou a etapa que tomou a decisão contestada.</summary>
public sealed record LugarContestadoDto(Guid Id, string Nome);

/// <summary>O que a pessoa contesta: a decisão da fase ou a da etapa, uma das duas, e o tipo dela.</summary>
public sealed record ContestacaoDoRecursoDto(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] LugarContestadoDto? Fase,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] LugarContestadoDto? Etapa,
    CodigoComRotulo<TipoMotivoDeDecisao> TipoDeDecisao);
