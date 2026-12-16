namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConfiguracaoResultanteDaRetificacaoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_FormularioObrigatorioRetirado_AcumulaRecusasComOuSemCiclo(bool comCiclo)
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(preparar: PrepararObrigatorio);
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        enviado["formularios"]!.AsArray().Clear();
        CicloNovoNoPedido[] ciclos = comCiclo ? [new("inexistente", null, "RESULTADO_PROVA", "DEFINITIVO")] : [];
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Correção",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), PublicacaoDeTeste.NovoAto(), ciclos);
        (Result resultado, _) = await cenario.Servicos.RetificarAsync(comando, new EsquemaDoDocumentoDaConfiguracao(), cenario.Documento);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
        [
            ("/documentosExigidos/exigencias/0/formularioCodigo", FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente),
            ("/formularios", FormularioProcessoErrorCodes.InscricaoSemFormularioObrigatorio),
            .. comCiclo ? new[] { ((string?)"ciclosNovos[0]", RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto) } : [],
            ("/formularios", RetificacaoErrorCodes.AlteracaoAindaNaoAceita),
        ]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Retificar_FormularioFacultativoRetiradoComExigencias_RecusaCadaVinculo(int quantidade)
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(quantidade, PrepararFacultativo);
        JsonObject enviado = SemFormularioFacultativo(cenario);
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            Enumerable.Range(0, quantidade).Select(i => ((string?)$"/documentosExigidos/exigencias/{i}/formularioCodigo", FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente)));
    }

    [Fact]
    public async Task Retificar_OrdemInternaDiferenteDoDocumento_RecusaNaOrdemDoDocumento()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(2, PrepararFacultativo, chaves: ["exigencia_9", "exigencia_10"]);
        cenario.Processo.DocumentosExigidos.Select(static e => e.Chave.Valor).Should().Equal("exigencia_9", "exigencia_10");
        JsonObject enviado = SemFormularioFacultativo(cenario);
        JsonArray exigencias = enviado["documentosExigidos"]!["exigencias"]!.AsArray();
        exigencias.Select(static e => e!["chave"]!.GetValue<string>()).Should().Equal("exigencia_10", "exigencia_9");
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("/documentosExigidos/exigencias/0/formularioCodigo", FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente),
            ("/documentosExigidos/exigencias/1/formularioCodigo", FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente));
    }

    [Fact]
    public async Task Retificar_FormularioFacultativoEExigenciasRetirados_Aceita()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(2, PrepararFacultativo);
        JsonObject enviado = SemFormularioFacultativo(cenario);
        enviado["documentosExigidos"]!["exigencias"]!.AsArray().Clear();
        enviado["documentosExigidos"]!["regrasDeComprovacao"]!.AsArray().Clear();
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
    }

    private static void PrepararObrigatorio(ProcessoSeletivo processo)
    {
        FormularioProcesso original = processo.Formularios.Single();
        processo.RemoverFormulario(original.Codigo, FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        FormularioDeclarado declarado = new(original.Codigo, processo.CronogramaFases.Single().Id, true);
        processo.DefinirFormulario(declarado, null, FormularioDeTeste.Paginas(), null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
    }

    private static void PrepararFacultativo(ProcessoSeletivo processo)
    {
        FormularioProcesso original = processo.Formularios.Single();
        processo.RemoverFormulario(original.Codigo, FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        foreach ((string codigo, bool obrigatorio) in new[] { (original.Codigo.Valor, false), ("AAA", true) })
        {
            FormularioDeclarado formulario = new(CodigoDoFormulario.Criar(codigo).Value!, processo.CronogramaFases.Single().Id, obrigatorio);
            processo.DefinirFormulario(formulario, null, FormularioDeTeste.Paginas(), null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        }
    }

    private static JsonObject SemFormularioFacultativo(CenarioDasExigenciasNaRetificacao cenario)
    {
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        JsonArray formularios = enviado["formularios"]!.AsArray();
        JsonNode formulario = formularios.Single(f => f!["codigo"]!.GetValue<string>() == FormularioDeTeste.FormularioDaInscricao.Valor)!;
        formularios.Remove(formulario);
        return enviado;
    }

    [Fact]
    public async Task Retificar_FormularioNovoRecusadoEOutrosInexistentes_RecusaSomenteVinculosPendentes()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        AcrescentarFormularioRecusado(enviado);
        AcrescentarExigencias(enviado);

        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.Errors.Where(static e => e.Error.Code == FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente)
            .Select(static e => e.Field).Should().Equal(
                "/documentosExigidos/exigencias/2/formularioCodigo",
                "/documentosExigidos/exigencias/3/formularioCodigo");
        resultado.Errors.Should().HaveCount(3);
        resultado.Errors.Should().Contain(e => e.Field == "/formularios/1/faseChave");
    }
    private static void AcrescentarFormularioRecusado(JsonObject enviado)
    {
        JsonArray formularios = enviado["formularios"]!.AsArray();
        JsonNode recusado = formularios[0]!.DeepClone();
        recusado["codigo"] = "RECUSADO";
        recusado["faseChave"] = "fase_inexistente";
        recusado["itens"] = new JsonArray();
        recusado["grupos"] = new JsonArray();
        formularios.Add(recusado);
    }

    private static void AcrescentarExigencias(JsonObject enviado)
    {
        JsonArray exigencias = enviado["documentosExigidos"]!["exigencias"]!.AsArray();
        JsonArray regras = enviado["documentosExigidos"]!["regrasDeComprovacao"]!.AsArray();
        foreach ((string chave, string codigo) in new[] { ("nova_a", "RECUSADO"), ("nova_b", "AUSENTE_A"), ("nova_c", "AUSENTE_B") })
        {
            JsonNode exigencia = exigencias[0]!.DeepClone();
            JsonNode regra = regras[0]!.DeepClone();
            exigencia["chave"] = chave;
            exigencia["formularioCodigo"] = codigo;
            regra["exigenciaChave"] = chave;
            exigencias.Add(exigencia);
            regras.Add(regra);
        }
    }

}
