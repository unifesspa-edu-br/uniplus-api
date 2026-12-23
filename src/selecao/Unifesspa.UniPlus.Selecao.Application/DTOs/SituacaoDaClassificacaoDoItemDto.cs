namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Se um item do edital tem cálculo da classificação e, sem ele, se já pode ser pedido.</summary>
public enum SituacaoDaClassificacaoDoItem
{
    /// <summary>Há cálculo concluído no ciclo atual do item, atualizado ou não.</summary>
    [CodigoDeContrato("CALCULADA", "Classificação calculada")]
    Calculada,

    /// <summary>O cálculo do ciclo atual parou num empate que nenhum critério do edital resolve.</summary>
    [CodigoDeContrato("INTERROMPIDA_POR_EMPATE", "Classificação interrompida por empate na última vaga")]
    InterrompidaPorEmpate,

    /// <summary>Não há cálculo e nada impede pedir um.</summary>
    [CodigoDeContrato("NAO_CALCULADA", "Classificação ainda não calculada")]
    NaoCalculada,

    /// <summary>Não há cálculo, e o pedido seria recusado.</summary>
    [CodigoDeContrato("CALCULO_IMPEDIDO", "Classificação não calculada: há pendências")]
    CalculoImpedido,

    /// <summary>A importação das notas foi confirmada há menos de cinco minutos, e o cálculo que ela inicia ainda não foi gravado.</summary>
    [CodigoDeContrato("EM_ANDAMENTO", "Classificação em cálculo")]
    EmAndamento,

    /// <summary>Passaram cinco minutos da confirmação, e o cálculo que ela inicia não foi gravado. A unidade responsável pode pedi-lo de novo.</summary>
    [CodigoDeContrato("NAO_CONCLUIDA", "Cálculo não concluído")]
    NaoConcluida,
}

/// <summary>Por que o cálculo registrado deixou de corresponder ao que se calcularia agora.</summary>
public enum MotivoDaDesatualizacaoDoCalculo
{
    [CodigoDeContrato("EDITAL_RETIFICADO", "O edital foi retificado depois do cálculo")]
    EditalRetificado,

    [CodigoDeContrato("FORMA_DE_CALCULAR_ALTERADA", "A forma de calcular do sistema mudou depois do cálculo")]
    FormaDeCalcularAlterada,

    /// <summary>Um novo pedido de cálculo seria recusado.</summary>
    [CodigoDeContrato("DADOS_COM_PENDENCIA", "Há pendência que impede calcular de novo")]
    DadosComPendencia,

    [CodigoDeContrato("DADOS_ALTERADOS", "Os dados usados mudaram depois do cálculo")]
    DadosAlterados,
}

/// <summary>A situação da classificação de um item do edital no instante da consulta. O pedido de cálculo confere tudo de novo.</summary>
/// <param name="CalculoId">O cálculo vigente; nulo quando não há nenhum.</param>
/// <param name="Desatualizado">Se um cálculo pedido agora partiria de outros dados; nulo quando não há cálculo.</param>
/// <param name="Motivo">O primeiro motivo de estar desatualizado; nulo quando está atualizado ou não há cálculo.</param>
/// <param name="Causas">
/// O que faria o pedido ser recusado, na mesma ordem da recusa; vazia quando nada impede. Nula quando as inscrições não foram conferidas,
/// porque o edital ou a forma de calcular já basta para dizer que o cálculo está desatualizado.
/// </param>
/// <param name="ConferidoEm">O instante a que a resposta se refere.</param>
public sealed record SituacaoDaClassificacaoDoItemDto(CodigoComRotulo<SituacaoDaClassificacaoDoItem> Situacao, Guid? CalculoId, bool? Desatualizado,
    CodigoComRotulo<MotivoDaDesatualizacaoDoCalculo>? Motivo, IReadOnlyList<CausaDoImpedimentoDoCalculoDto>? Causas, DateTimeOffset ConferidoEm);

/// <summary>Uma causa que faria o pedido de cálculo ser recusado.</summary>
/// <param name="Codigo">O mesmo código de erro da recusa.</param>
/// <param name="Mensagem">O texto para quem opera, sem identificar inscrição.</param>
public sealed record CausaDoImpedimentoDoCalculoDto(string Codigo, string Mensagem);
