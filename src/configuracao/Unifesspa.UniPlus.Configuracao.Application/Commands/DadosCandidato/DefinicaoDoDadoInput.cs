namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Corpo da alteração da definição de um dado do administrador. O eixo que o tipo do dado não
/// aceita não se informa. Por tipo: o dado declarado envia domínio, cardinalidade, fonte dos valores
/// (categórico), formato (texto) e escopo; o derivado por regra envia domínio (booleano ou
/// categórico) e escopo, e não envia cardinalidade, fonte nem formato; o agregado não envia domínio,
/// cardinalidade, fonte, formato nem escopo. Em todo tipo se enviam o ponto de resolução, a
/// classificação de proteção, a finalidade e a hipótese legal.
/// </summary>
public sealed record DefinicaoDoDadoInput(
    string PontoResolucao,
    [property: AceitaCodigosDe<ClassificacaoDeProtecao>] string ClassificacaoProtecao,
    string FinalidadeTratamento,
    [property: AceitaCodigosDe<HipoteseLegalTratamento>] string HipoteseLegal,
    [property: AceitaCodigosDe<TipoDoDado>] string? Dominio = null,
    [property: AceitaCodigosDe<QuantidadeDeValores>] string? Cardinalidade = null,
    [property: AceitaCodigosDe<FonteValoresDado>] string? FonteValores = null,
    [property: AceitaCodigosDe<FormatoTexto>] string? Formato = null,
    [property: AceitaCodigosDe<EscopoDado>] string? Escopo = null);
