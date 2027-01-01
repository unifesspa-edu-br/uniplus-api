namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class IdentificadoresDosFormulariosNaRetificacaoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_AlteracoesRecusadas_IdentificaFormularios(bool analise)
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(preparar: Preparar);
        cenario.ConcluirFase();
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        JsonArray formularios = enviado["formularios"]!.AsArray();
        string retirado = formularios[1]!["codigo"]!.GetValue<string>();
        string mantido = formularios[2]!["codigo"]!.GetValue<string>();
        Alterar(formularios);
        IReadOnlyList<FieldError> erros = await ExecutarAsync(cenario, enviado, analise);
        ConferirAlteracoes(erros, mantido, retirado);
    }

    private static void ConferirAlteracoes(IReadOnlyList<FieldError> erros, string mantido, string retirado)
    {
        Conferir(erros, "/formularios/0", RetificacaoErrorCodes.AlteracaoAindaNaoAceita, "NOVO");
        Conferir(erros, "/formularios/1/obrigatorio", RetificacaoErrorCodes.AlteracaoAindaNaoAceita, mantido);
        Conferir(erros, "/formularios", RetificacaoErrorCodes.AlteracaoAindaNaoAceita, retirado);
        Conferir(erros, "/formularios/1/obrigatorio", RetificacaoErrorCodes.FaseConcluidaAlterada, mantido);
        Conferir(erros, "/formularios", RetificacaoErrorCodes.FaseConcluidaAlterada, retirado);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_MudancaDeFase_IdentificaFormulario(bool analise)
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        enviado["formularios"]![0]!["faseChave"] = "outra";
        IReadOnlyList<FieldError> erros = await ExecutarAsync(cenario, enviado, analise);
        Conferir(erros, "/formularios/0/faseChave", RetificacaoErrorCodes.AlteracaoAindaNaoAceita, "INSCRICAO");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_ExigenciaDeFormularioRetirado_IdentificaFormulario(bool analise)
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(preparar: PrepararFacultativo);
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        JsonArray formularios = enviado["formularios"]!.AsArray();
        JsonNode retirado = formularios.Single(f => f!["codigo"]!.GetValue<string>() == "INSCRICAO")!;
        formularios.Remove(retirado);
        IReadOnlyList<FieldError> erros = await ExecutarAsync(cenario, enviado, analise);
        Conferir(erros, "/documentosExigidos/exigencias/0/formularioCodigo",
            FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente, "INSCRICAO");
    }

    private static void PrepararFacultativo(ProcessoSeletivo processo)
    {
        FormularioProcesso original = FormularioDeTeste.DaInscricao(processo);
        processo.RemoverFormulario(original.Codigo, FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        foreach ((string codigo, bool obrigatorio) in new[] { (original.Codigo.Valor, false), ("AAA", true) })
        {
            FormularioDeclarado formulario = new(CodigoDoFormulario.Criar(codigo).Value!, processo.CronogramaFases.Single().Id, obrigatorio);
            processo.DefinirFormulario(formulario, null, FormularioDeTeste.Paginas(), null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        }
    }

    private static void Preparar(ProcessoSeletivo processo)
    {
        processo.RemoverFormulario(FormularioDeTeste.DaInscricao(processo).Codigo, FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        foreach (string codigo in new[] { "AAA", "BBB", "CCC", "INSCRICAO" })
        {
            FormularioDeclarado formulario = new(CodigoDoFormulario.Criar(codigo).Value!, processo.CronogramaFases.Single().Id, true);
            processo.DefinirFormulario(formulario, null, FormularioDeTeste.Paginas(), null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        }
    }

    private static void Alterar(JsonArray formularios)
    {
        JsonNode primeiro = formularios[0]!.DeepClone();
        JsonNode novo = formularios[1]!.DeepClone();
        JsonNode mantido = formularios[2]!.DeepClone();
        JsonNode ultimo = formularios[3]!.DeepClone();
        novo["codigo"] = "NOVO";
        novo["itens"] = new JsonArray();
        novo["grupos"] = new JsonArray();
        mantido["obrigatorio"] = false;
        formularios.Clear();
        formularios.Add(novo);
        formularios.Add(mantido);
        formularios.Add(ultimo);
        formularios.Add(primeiro);
    }

    private static void Conferir(IReadOnlyList<FieldError> erros, string campo, string codigo, string formulario) =>
        erros.Should().Contain(e => e.Field == campo && e.Error.Code == codigo && e.Identificadores != null
            && e.Identificadores.Contains(new IdentificadorDoItem("formularios", formulario)));

    private static async Task<IReadOnlyList<FieldError>> ExecutarAsync(CenarioDasExigenciasNaRetificacao cenario, JsonObject enviado, bool analise)
    {
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Correção",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), PublicacaoDeTeste.NovoAto());
        var esquema = new EsquemaDoDocumentoDaConfiguracao();
        (Result resultado, _) = await cenario.Servicos.RetificarAsync(comando, esquema, cenario.Documento);
        if (!analise) return resultado.Errors;
        Result<AnaliseDaRetificacaoDto> resultadoDaAnalise = await AnalisarAsync(cenario, comando, esquema);
        resultadoDaAnalise.IsSuccess.Should().BeTrue();
        return resultadoDaAnalise.Value!.Errors;
    }

    private static Task<Result<AnaliseDaRetificacaoDto>> AnalisarAsync(CenarioDasExigenciasNaRetificacao cenario,
        RetificarProcessoSeletivoCommand comando, EsquemaDoDocumentoDaConfiguracao esquema)
    {
        ServicosDoCongelamentoDeTeste servicos = cenario.Servicos;
        servicos.Repositorio.ObterComConfiguracaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        IVerificadorDeAcesso acesso = Substitute.For<IVerificadorDeAcesso>();
        acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        ConferenciaDaAnaliseDaRetificacao conferencia = new(servicos.Comparacao, servicos.LeituraDoInstante(), servicos.AtoEDocumento(), servicos.Repositorio, servicos.Aplicacao(), servicos.Conferencia(), servicos.AssinantesDasFasesNaAnalise());
        AnaliseDaRetificacao analise = new(servicos.Repositorio, acesso, servicos.UnitOfWork, servicos.LeituraDoPedido(esquema), servicos.LeituraDaBase(), conferencia);
        AnalisarRetificacaoQuery consulta = new(comando.ProcessoSeletivoId, comando.Precondicao, JsonSerializer.Deserialize<JsonElement>(comando.Configuracao!),
            comando.CiclosNovos, comando.Edital.PeriodoInscricaoInicio, comando.Edital.PeriodoInscricaoFim, comando.Ato!.TipoAtoCodigo);
        return analise.AnalisarAsync(consulta, CancellationToken.None);
    }
}
