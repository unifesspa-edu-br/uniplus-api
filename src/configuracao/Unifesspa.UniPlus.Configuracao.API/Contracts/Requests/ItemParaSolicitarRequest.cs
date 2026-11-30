namespace Unifesspa.UniPlus.Configuracao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Um item do catálogo que o administrador escolheu enviar. Declara no contrato o vocabulário do cadastro.</summary>
public sealed record ItemParaSolicitarRequest(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    [property: VocabularioFechado(CadastrosDaProtecaoDoCatalogo.TipoDocumento, CadastrosDaProtecaoDoCatalogo.Dado)]
    string? Cadastro,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    Guid? Id);
