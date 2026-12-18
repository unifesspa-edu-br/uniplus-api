namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Services;

/// <summary>
/// O que a montagem das regras de comprovação precisa já lido: o processo, o cadastro de tipos de documento,
/// e, quando uma regra declara gatilho ou dado comprovado, o catálogo de
/// dados. Sem regra de documento com gatilho o catálogo não é lido e vem nulo.
/// </summary>
internal sealed record ContextoDaMontagemDasExigencias(
    ProcessoSeletivo Processo,
    ITipoDocumentoReader TiposDeDocumento,
    DadosDoGatilho? Dados,
    ReconhecimentoDasExigencias Reconhecimento)
{
    public ListasVaziasJaGravadas? ListasVaziasJaGravadas { get; init; }
}
