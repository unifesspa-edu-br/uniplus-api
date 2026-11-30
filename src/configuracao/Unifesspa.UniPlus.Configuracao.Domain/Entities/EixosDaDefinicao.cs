namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Os eixos de definição e de proteção que a alteração da definição do dado troca juntos. O escopo é
/// opcional porque a proposta sem escopo válido deixa o que o dado já tem.
/// </summary>
internal readonly record struct EixosDaDefinicao(
    TipoDoDado Dominio,
    QuantidadeDeValores Cardinalidade,
    FonteValoresDado? FonteValores,
    FormatoTexto? Formato,
    string PontoResolucao,
    EscopoDado? Escopo,
    ClassificacaoDeProtecao Classificacao,
    string Finalidade,
    HipoteseLegalTratamento Hipotese);
