namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRetificacaoDeBancaMantida;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class ListasVaziasNoFormularioNovoRetificadoTests
{
    [Theory]
    [InlineData(false, false, "CATEGORIA_TESTE", "NENHUM_DE")]
    [InlineData(false, true, "CATEGORIA_TESTE", "NENHUM_DE")]
    [InlineData(false, true, "OUTRA_CATEGORIA", "NENHUM_DE")]
    [InlineData(false, true, "CATEGORIA_TESTE", "ALGUM_DE")]
    [InlineData(true, false, "CATEGORIA_TESTE", "NENHUM_DE")]
    [InlineData(true, true, "CATEGORIA_TESTE", "NENHUM_DE")]
    [InlineData(true, true, "OUTRA_CATEGORIA", "NENHUM_DE")]
    [InlineData(true, true, "CATEGORIA_TESTE", "ALGUM_DE")]
    public async Task Retificar_ExibicaoNoFormularioNovo_ExigeParGravado(bool grupo, bool gravada, string dado, string operador)
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(gravada);
        JsonObject anterior = DocumentoComFormulario(cenario);
        JsonObject enviado = anterior.DeepClone().AsObject();
        enviado["formularios"]!.AsArray().Add(FormularioNovo(cenario, grupo, dado, operador));
        (Result resposta, _) = await Retificar(cenario, anterior, enviado);
        bool aceita = gravada && dado == "CATEGORIA_TESTE" && operador == "NENHUM_DE";
        if (aceita) resposta.IsSuccess.Should().BeTrue(string.Join("; ", resposta.Errors.Select(e => $"{e.Field}: {e.Error.Code}: {e.Error.Message}")));
        else resposta.Errors.Should().Contain(e => e.Error.Message.Contains("Informe ao menos um valor.", StringComparison.Ordinal), string.Join("; ", resposta.Errors.Select(e => $"{e.Field}: {e.Error.Message}")));
    }

    [Fact]
    public async Task Retificar_ExibicaoDeItemMantido_RecusaAlteracao()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(false);
        JsonObject anterior = DocumentoComFormulario(cenario);
        anterior["formularios"]![0]!["itens"] = new JsonArray(Item());
        JsonObject enviado = anterior.DeepClone().AsObject();
        enviado["formularios"]![0]!["itens"]![0]!["exibicao"] = Condicao("CATEGORIA_TESTE", "NENHUM_DE");
        (Result resposta, _) = await Retificar(cenario, anterior, enviado);
        resposta.Errors.Should().Contain(e => e.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita && e.Field!.StartsWith("/formularios/0/itens", StringComparison.Ordinal));
    }

    private static CenarioDeRetificacaoPublicada Cenario(bool gravada)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        ProcessoSeletivo copia = NovoProcessoConforme();
        if (gravada) copia.Etapas.Single().DefinirCondicaoDoPublico(Predicado());
        cenario.ComConfiguracaoPublicadaDe(copia);
        ConfigurarCatalogos(cenario);
        return cenario;
    }

    private static void ConfigurarCatalogos(CenarioDeRetificacaoPublicada cenario)
    {
        DadoCandidatoView item = DadoCitadoDeTeste.DadoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL") with { PontoResolucao = "INSCRICAO" };
        DadoCandidatoView membro = item with { Codigo = "RENDA_MEMBRO", Binding = "CAMPO_FORMULARIO:RENDA_MEMBRO", Escopo = CodigoComRotulo<EscopoDado>.De(CatalogoDe<EscopoDado>.Obter("MEMBRO_GRUPO")) };
        DadoCandidatoView categoria = CatalogoDoConjuntoBasico.Dados.Single(d => d.Codigo == "COR_RACA");
        DadoCandidatoView primeira = categoria with { Codigo = "CATEGORIA_TESTE", Binding = "CAMPO_FORMULARIO:CATEGORIA_TESTE" };
        DadoCandidatoView outra = categoria with { Codigo = "OUTRA_CATEGORIA", Binding = "CAMPO_FORMULARIO:OUTRA_CATEGORIA" };
        IReadOnlyList<DadoCandidatoView> dados = CatalogoDoConjuntoBasico.Com([item, membro, primeira, outra]);
        IDadoCandidatoReader catalogo = Substitute.For<IDadoCandidatoReader>();
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns(dados);
        cenario.Servicos.ComCatalogoDeDados(catalogo);
        cenario.Servicos.CadastrosDaRetificacao.DadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>()).Returns(dados);
    }

    private static PredicadoDnf Predicado() => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, CondicaoDnf.Criar("CATEGORIA_TESTE", Operador.NenhumDe, JsonSerializer.SerializeToElement(Array.Empty<string>())).Value!)]).Value!;

    private static JsonObject DocumentoComFormulario(CenarioDeRetificacaoPublicada cenario)
    {
        JsonObject documento = Documento(cenario);
        documento["formularios"] = new JsonArray(new JsonObject
        {
            ["codigo"] = FormularioDeTeste.DaInscricao(cenario.Processo).Codigo.Valor,
            ["faseChave"] = cenario.Processo.CronogramaFases.Single().Chave.Valor,
        }, new JsonObject { ["codigo"] = HomologacaoDasInscricoesDeTeste.FormularioDoRecurso });
        return documento;
    }

    private static JsonObject FormularioNovo(CenarioDeRetificacaoPublicada cenario, bool grupo, string dado, string operador)
    {
        JsonObject formulario = JsonNode.Parse("""{"codigo":"ZZZ_NOVO","obrigatorio":true,"titulo":"Novo","paginas":[{"codigo":"DADOS","tipo":"SECAO","titulo":"Dados"},{"codigo":"REVISAO","tipo":"BLOCO","bloco":"REVISAO_E_ACEITE","titulo":"Revisão"}]}""")!.AsObject();
        formulario["faseChave"] = cenario.Processo.CronogramaFases.Single().Chave.Valor;
        JsonObject elemento = grupo ? Grupo() : Item();
        elemento["exibicao"] = Condicao(dado, operador);
        JsonObject citado = JsonNode.Parse("""{"paginaCodigo":"DADOS","ordem":0,"rotulo":"Dado da condição","obrigatoriedade":{"tipo":"SEMPRE"}}""")!.AsObject();
        citado["codigoDoDado"] = dado;
        formulario["itens"] = grupo ? new JsonArray(citado) : new JsonArray(citado, elemento);
        if (grupo) formulario["grupos"] = new JsonArray(elemento);
        return formulario;
    }

    private static JsonObject Item() => JsonNode.Parse("""{"codigoDoDado":"TEM_RENDA","paginaCodigo":"DADOS","ordem":1,"rotulo":"Tem renda?","obrigatoriedade":{"tipo":"SEMPRE"}}""")!.AsObject();

    private static JsonObject Grupo() => JsonNode.Parse("""{"codigo":"FAMILIA","paginaCodigo":"DADOS","ordem":1,"rotulo":"Família","minimo":0,"maximo":5,"incluiCandidato":false,"obrigatoriedade":{"tipo":"NUNCA"},"subitens":[{"codigoDoDado":"RENDA_MEMBRO","ordem":0,"rotulo":"Renda","obrigatoriedade":{"tipo":"SEMPRE"}}]}""")!.AsObject();

    private static JsonArray Condicao(string dado, string operador) => new JsonArray(new JsonArray(new JsonObject
    {
        ["codigoDoDado"] = dado,
        ["operador"] = operador,
        ["valor"] = new JsonArray(),
    }));

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> Retificar(CenarioDeRetificacaoPublicada cenario, JsonObject anterior, JsonObject enviado)
    {
        IEsquemaDoDocumentoDaConfiguracao esquema = Substitute.For<IEsquemaDoDocumentoDaConfiguracao>();
        esquema.Forma.Returns(new EsquemaDoDocumentoDaConfiguracao().Forma);
        esquema.Avaliar(Arg.Any<JsonObject>()).Returns([]);
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Retificação",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());
        return cenario.Servicos.RetificarAsync(comando, esquema, anterior);
    }
}
