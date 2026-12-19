namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RetiradaConjuntaDeFormularioEExigenciaTests
{
    [Fact]
    public async Task Retificar_FormularioFacultativoEExigenciaLigadaRetirados_AplicaNaNovaVersao()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(preparar: PrepararFormularios);
        string codigo = FormularioDeTeste.FormularioDaInscricao.Valor;
        ConferirEstadoInicial(cenario, codigo);
        JsonObject enviado = SemFormularioEExigencia(cenario, codigo);
        cenario.Servicos.ComCanonicalizer(new SnapshotPublicacaoCanonicalizer());
        VersaoConfiguracao? versao = null;
        cenario.Servicos.Repositorio.AdicionarVersaoConfiguracaoAsync(Arg.Do<VersaoConfiguracao>(v => versao = v), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        Result resultado = await cenario.RetificarAsync(enviado);

        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(e => $"{e.Field}: {e.Error.Code}")));
        await cenario.Servicos.Repositorio.Received(1).AdicionarVersaoConfiguracaoAsync(Arg.Any<VersaoConfiguracao>(), Arg.Any<CancellationToken>());
        ConferirVersao(versao, codigo);
    }

    private static void ConferirEstadoInicial(CenarioDasExigenciasNaRetificacao cenario, string codigo)
    {
        cenario.Processo.Formularios.Single(f => f.Codigo.Valor == codigo).Obrigatorio.Should().BeFalse();
        cenario.Processo.RegrasDeComprovacao.Single().DocumentoExigido!.FormularioCodigo.Valor.Should().Be(codigo);
    }

    private static void ConferirVersao(VersaoConfiguracao? versao, string codigo)
    {
        versao.Should().NotBeNull();
        versao!.NumeroVersao.Should().Be(2);
        JsonObject configuracao = JsonNode.Parse(versao.ConfiguracaoCongelada)!.AsObject();
        JsonArray formularios = configuracao["formularios"]!.AsArray();
        formularios.Should().NotContain(f => f!["codigo"]!.GetValue<string>() == codigo);
        formularios.Should().HaveCount(2);
        formularios.Should().Contain(f => f!["codigo"]!.GetValue<string>() == "RECURSO_RESULTADO");
        JsonNode formulario = formularios.Single(f => f!["codigo"]!.GetValue<string>() == "AAA")!;
        formulario["codigo"]!.GetValue<string>().Should().Be("AAA");
        formulario["obrigatorio"]!.GetValue<bool>().Should().BeTrue();
        configuracao["documentosExigidos"]!["exigencias"]!.AsArray().Should().BeEmpty();
        configuracao["regrasDeComprovacao"]!.AsArray().Should().BeEmpty();
    }

    private static JsonObject SemFormularioEExigencia(CenarioDasExigenciasNaRetificacao cenario, string codigo)
    {
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        JsonArray formularios = enviado["formularios"]!.AsArray();
        formularios.Remove(formularios.Single(f => f!["codigo"]!.GetValue<string>() == codigo));
        enviado["documentosExigidos"]!["exigencias"]!.AsArray().Clear();
        enviado["documentosExigidos"]!["regrasDeComprovacao"]!.AsArray().Clear();
        return enviado;
    }

    private static void PrepararFormularios(ProcessoSeletivo processo)
    {
        FormularioProcesso original = FormularioDeTeste.DaInscricao(processo);
        processo.RemoverFormulario(original.Codigo, FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        foreach ((string codigo, bool obrigatorio) in new[] { (original.Codigo.Valor, false), ("AAA", true) })
        {
            FormularioDeclarado formulario = new(CodigoDoFormulario.Criar(codigo).Value!, processo.CronogramaFases.Single().Id, obrigatorio);
            processo.DefinirFormulario(formulario, null, FormularioDeTeste.Paginas(), null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        }
    }
}
