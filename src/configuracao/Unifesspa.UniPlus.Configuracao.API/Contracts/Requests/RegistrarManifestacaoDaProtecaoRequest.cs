namespace Unifesspa.UniPlus.Configuracao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Corpo da manifestação técnica sobre a proteção de um item com aprovação solicitada. Declara no contrato o
/// vocabulário do cadastro e do parecer; a recusa do valor fora dele continua sendo do handler.
/// </summary>
/// <param name="Ciclo">O ciclo de aprovação lido em <c>aprovacao.ciclo</c> do item.</param>
/// <param name="Texto">Até 2.000 caracteres; obrigatório em <c>RECOMENDA_AJUSTE</c> e <c>RECOMENDA_NAO_USO</c>.</param>
public sealed record RegistrarManifestacaoDaProtecaoRequest(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    [property: VocabularioFechado(CadastrosDaProtecaoDoCatalogo.TipoDocumento, CadastrosDaProtecaoDoCatalogo.Dado)]
    string? Cadastro,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    Guid? ItemId,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    int? Ciclo,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    [property: VocabularioFechado(
        PareceresDaManifestacaoDoCatalogo.RecomendaAprovacao,
        PareceresDaManifestacaoDoCatalogo.RecomendaAjuste,
        PareceresDaManifestacaoDoCatalogo.RecomendaNaoUso)]
    string? Parecer,
    string? Texto = null)
{
    // O corpo continua plano, porque é o contrato; o comando recebe as partes agrupadas, ainda não conferidas.
    public RegistrarManifestacaoDaProtecaoCommand ParaComando() => new(new ItemInformado(Cadastro, ItemId), Ciclo, new ConteudoInformado(Parecer, Texto));
}
