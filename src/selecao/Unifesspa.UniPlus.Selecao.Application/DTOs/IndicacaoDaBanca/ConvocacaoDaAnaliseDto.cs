namespace Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Onde está, numa análise, uma pessoa convocada.</summary>
public enum SituacaoNaAnalise
{
    [CodigoDeContrato("ENVIO_NAO_CONCLUIDO", "Ainda não concluiu o envio")]
    EnvioNaoConcluido,

    /// <summary>O dado não é nomeado.</summary>
    [CodigoDeContrato("DADO_AUSENTE_NA_INSCRICAO", "Falta um dado na inscrição")]
    DadoAusenteNaInscricao,

    [CodigoDeContrato("ESPERA_INDICACAO", "Espera a indicação da unidade")]
    EsperaIndicacao,

    [CodigoDeContrato("ESPERA_DISTRIBUICAO", "Espera a distribuição pelo sistema")]
    EsperaDistribuicao,

    [CodigoDeContrato("COM_BANCA", "Com banca")]
    ComBanca,
}

/// <summary>A chamada em que a pessoa foi convocada.</summary>
public sealed record ChamadaDaConvocacaoDto(Guid Id, int Numero);

/// <param name="Codigo">O código da modalidade.</param>
/// <param name="Nome">O nome dela no edital.</param>
public sealed record ModalidadeNaAnaliseDto(string Codigo, string Nome);

/// <param name="Id">A banca.</param>
/// <param name="Numero">A posição dela entre as bancas da análise, a partir de 1.</param>
public sealed record BancaDaConvocacaoDto(Guid Id, int Numero);

/// <summary>Uma pessoa convocada numa chamada e onde ela está na análise.</summary>
public sealed record ConvocacaoDaAnaliseDto
{
    public required Guid ConvocacaoId { get; init; }

    public required string NumeroInscricao { get; init; }

    /// <summary>O nome de exibição, o social quando a pessoa o prefere; ausente quando a inscrição não tem nome.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Nome { get; init; }

    public required ModalidadeNaAnaliseDto Modalidade { get; init; }

    public required string Curso { get; init; }

    public required string CidadeDoLocalDeOferta { get; init; }

    public required ChamadaDaConvocacaoDto Chamada { get; init; }

    public required CodigoComRotulo<SituacaoNaAnalise> Situacao { get; init; }

    /// <summary>A banca da pessoa na análise; ausente quando ela não tem.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BancaDaConvocacaoDto? Banca { get; init; }

    /// <summary>
    /// Motivos da espera por entrevista automática: SEM_HORARIO_LIVRE, SEM_DURACAO_NA_ANALISE e SEM_BANCA_COMPLETA.
    /// Vazia quando não se aplica ou quando ainda há horário disponível. A informação pode mudar a qualquer momento.
    /// </summary>
    public required IReadOnlyList<CodigoComRotulo<MotivoDaEsperaPorEntrevista>> MotivosDaEsperaPorEntrevista { get; init; }

    /// <summary>
    /// Motivos para remarcar a entrevista futura: BANCA_INCOMPLETA e ENVIO_PRORROGADO. Vazia quando não se aplica.
    /// A informação pode mudar a qualquer momento.
    /// </summary>
    public required IReadOnlyList<CodigoComRotulo<MotivoParaRemarcarEntrevista>> MotivosParaRemarcarEntrevista { get; init; }

    /// <summary>Só vem na avaliação biopsicossocial; vazia quando nada foi informado.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>? Deficiencias { get; init; }

    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(ConvocacaoDaAnaliseDto);
}
