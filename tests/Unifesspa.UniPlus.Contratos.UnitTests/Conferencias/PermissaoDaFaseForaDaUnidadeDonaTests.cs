namespace Unifesspa.UniPlus.Contratos.UnitTests.SolutionRules;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Contratos.UnitTests.Hosting;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Controllers;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// A permissão da ação da fase se decide na unidade da fase (ADR-0159). O filtro da permissão no processo decide na unidade
/// dona, e nenhuma ação pode pedir a ele uma permissão da fase.
/// </summary>
public sealed class PermissaoDaFaseForaDaUnidadeDonaTests
{
    private static readonly PermissaoSelecao[] PermissoesDaFase =
    [
        PermissaoSelecao.DocumentosDaFasePublicar,
        PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo,
        PermissaoSelecao.ManifestacoesDeInteresseConsultar,
    ];

    [Fact(DisplayName = "Nenhuma ação confere na unidade dona uma permissão da fase")]
    public void Acoes_NaoDecidemAPermissaoDaFaseNaUnidadeDona()
    {
        ControllerActionDescriptor[] acoes = Acoes();

        acoes.SelectMany(static a => a.EndpointMetadata.OfType<ExigePermissaoNoProcessoAttribute>()).Should().NotBeEmpty();
        acoes.Where(static a => DecideNaUnidadeDona(a.EndpointMetadata)).Select(static a => a.DisplayName).Should().BeEmpty();
    }

    [Fact(DisplayName = "A publicação do item previsto é decidida só pelo filtro da fase")]
    public void PublicacaoDoItem_UsaSoOFiltroDaFase()
    {
        IList<object> metadados = Acoes().Where(static a => a.ControllerTypeInfo.AsType() == typeof(ProdutosPrevistosDoProcessoController)
                && a.ActionName == nameof(ProdutosPrevistosDoProcessoController.Publicar))
            .Should().ContainSingle().Which.EndpointMetadata;

        metadados.OfType<ExigePublicarItemDaFaseAttribute>().Should().ContainSingle();
        metadados.OfType<ExigePermissaoNoProcessoAttribute>().Should().BeEmpty();
    }

    [Fact(DisplayName = "A publicação do resultado de uma chamada é decidida só pelo filtro do resultado da chamada")]
    public void PublicacaoDaChamada_UsaSoOFiltroDaChamada()
    {
        IList<object> metadados = Acoes().Where(static a => a.ControllerTypeInfo.AsType() == typeof(ProdutosPrevistosDoProcessoController)
                && a.ActionName == nameof(ProdutosPrevistosDoProcessoController.PublicarResultadoDaChamada))
            .Should().ContainSingle().Which.EndpointMetadata;

        metadados.OfType<ExigePublicarResultadoDaChamadaAttribute>().Should().ContainSingle();
        metadados.OfType<ExigePublicarItemDaFaseAttribute>().Should().BeEmpty();
        metadados.OfType<ExigePermissaoNoProcessoAttribute>().Should().BeEmpty();
    }

    [Fact(DisplayName = "Todo o envio do arquivo da fase é decidido só pelo filtro da fase")]
    public void DocumentosDaFase_UsamSoOFiltroDaFase()
    {
        ControllerActionDescriptor[] acoes = [.. Acoes().Where(static a => a.ControllerTypeInfo.AsType() == typeof(DocumentosDaFaseAPublicarController))];

        acoes.Should().HaveCount(5);
        acoes.Should().OnlyContain(static a => a.EndpointMetadata.OfType<ExigePublicarDocumentosDaFaseAttribute>().Count() == 1);
        acoes.SelectMany(static a => a.EndpointMetadata.OfType<ExigePermissaoNoProcessoAttribute>()).Should().BeEmpty();
    }

    [Fact(DisplayName = "A conferência reconhece a permissão da fase pedida ao filtro da unidade dona")]
    public void PermissaoDaFaseNoFiltroDoProcesso_EReconhecida()
    {
        DecideNaUnidadeDona([new ExigePermissaoNoProcessoAttribute(PermissaoSelecao.DocumentosDaFasePublicar)]).Should().BeTrue();
        DecideNaUnidadeDona([new ExigePermissaoNoProcessoAttribute(PermissaoSelecao.ManifestacoesDeInteresseConsultar)]).Should().BeTrue();
        DecideNaUnidadeDona([new ExigePermissaoNoProcessoAttribute(PermissaoSelecao.ProcessosPublicar)]).Should().BeFalse();
    }

    private static bool DecideNaUnidadeDona(IList<object> metadados) =>
        metadados.OfType<ExigePermissaoNoProcessoAttribute>().Any(static e => PermissoesDaFase.Contains(e.Permissao));

    private static ControllerActionDescriptor[] Acoes() =>
        [.. HostsDoProdutoIniciados.Executaveis
            .SelectMany(executavel => HostsDoProdutoIniciados.Obter(executavel).ProvedorDeServicos
                .GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items)
            .OfType<ControllerActionDescriptor>()];
}
