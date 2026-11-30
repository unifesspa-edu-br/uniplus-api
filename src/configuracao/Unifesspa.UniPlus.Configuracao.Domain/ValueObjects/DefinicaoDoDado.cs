namespace Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Os eixos que o administrador informa ao alterar a definição de um dado que cadastrou (ADR-0136).
/// O eixo que o tipo do dado não aceita vem ausente: o derivado por regra infere a
/// cardinalidade e a fonte do domínio, e o agregado infere o domínio, a cardinalidade, a fonte e o
/// escopo do dado de membro. O código que não é do vocabulário vem como desconhecido, e quem confere
/// a definição recusa cada eixo com o código de erro do próprio campo.
/// </summary>
public sealed record DefinicaoDoDado(
    CodigoInformado<TipoDoDado> Dominio,
    CodigoInformado<QuantidadeDeValores> Cardinalidade,
    CodigoInformado<FonteValoresDado> FonteValores,
    CodigoInformado<FormatoTexto> Formato,
    string PontoResolucao,
    CodigoInformado<EscopoDado> Escopo,
    CodigoInformado<ClassificacaoDeProtecao> ClassificacaoProtecao,
    string FinalidadeTratamento,
    CodigoInformado<HipoteseLegalTratamento> HipoteseLegal);
