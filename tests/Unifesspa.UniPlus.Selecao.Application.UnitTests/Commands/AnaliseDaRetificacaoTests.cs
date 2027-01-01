namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AnaliseDaRetificacaoTests
{
    [Fact]
    public async Task Analisar_FormaRecusada_NaoConsultaProcessoEDescartaAlteracoes()
    {
        ServicosDoCongelamentoDeTeste servicos = new();
        Result<AnaliseDaRetificacaoDto> resultado = await Criar(servicos).AnalisarAsync(Consulta(default), CancellationToken.None);
        resultado.Value!.Errors.Should().NotBeEmpty();
        resultado.Value.PartesAlteradas.Should().BeEmpty();
        await servicos.Repositorio.DidNotReceiveWithAnyArgs().ObterComConfiguracaoAsync(default, default);
        await AfirmarDescarteSemGravacaoAsync(servicos);
    }

    [Fact]
    public async Task Analisar_ExcecaoNaLeitura_DescartaAlteracoes()
    {
        ServicosDoCongelamentoDeTeste servicos = new();
        servicos.Repositorio.ObterComConfiguracaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns<Task<Unifesspa.UniPlus.Selecao.Domain.Entities.ProcessoSeletivo?>>(_ => throw new InvalidOperationException());
        Func<Task> acao = async () => await Criar(servicos).AnalisarAsync(Consulta(JsonSerializer.SerializeToElement(new { })), CancellationToken.None);
        await acao.Should().ThrowAsync<InvalidOperationException>();
        await AfirmarDescarteSemGravacaoAsync(servicos);
    }

    [Fact]
    public async Task Analisar_BaseAntiga_RecusaEDescartaAlteracoes()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        ServicosDoCongelamentoDeTeste servicos = cenario.Servicos;
        servicos.Repositorio.ObterComConfiguracaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        AnalisarRetificacaoQuery consulta = Consulta(JsonSerializer.SerializeToElement(new { })) with { ProcessoId = cenario.Processo.Id, Precondicao = PrecondicaoIfMatch.DeTags(["\"antiga\""]) };
        Result<AnaliseDaRetificacaoDto> resultado = await Criar(servicos).AnalisarAsync(consulta, CancellationToken.None);
        resultado.Error!.Code.Should().Be("Precondicao.Falhou");
        await AfirmarDescarteSemGravacaoAsync(servicos);
    }

    [Fact]
    public async Task Analisar_SituacaoInvalidaEBaseAntiga_RecusaSituacaoPrimeiro()
    {
        CenarioDeRetificacaoPublicada publicado = CenarioDeRetificacaoPublicada.Publicado();
        ProcessoSeletivo rascunho = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        ServicosDoCongelamentoDeTeste servicos = publicado.Servicos;
        servicos.Repositorio.ObterComConfiguracaoAsync(rascunho.Id, Arg.Any<CancellationToken>()).Returns(rascunho);
        servicos.Repositorio.ObterVersaoAtualAsync(rascunho.Id, Arg.Any<CancellationToken>()).Returns(await servicos.Repositorio.ObterVersaoAtualAsync(publicado.Processo.Id));
        AnalisarRetificacaoQuery consulta = Consulta(JsonSerializer.SerializeToElement(new { })) with { ProcessoId = rascunho.Id, Precondicao = PrecondicaoIfMatch.DeTags(["\"antiga\""]) };
        Result<AnaliseDaRetificacaoDto> resultado = await Criar(servicos).AnalisarAsync(consulta, CancellationToken.None);
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.TransicaoInvalida");
        await AfirmarDescarteSemGravacaoAsync(servicos);
    }

    [Fact]
    public async Task Analisar_SemMudanca_DevolvePartesVaziasEDescartaAlteracoes()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        ServicosDoCongelamentoDeTeste servicos = cenario.Servicos;
        servicos.Repositorio.ObterComConfiguracaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(Result<JsonObject>.Success(new JsonObject()));
        servicos.Comparacao = new ComparacaoComAVersaoBase(projecao, ServicosDoCongelamentoDeTeste.EsquemaVazio());
        Result<AnaliseDaRetificacaoDto> resultado = await Criar(servicos).AnalisarAsync(Consulta(JsonSerializer.SerializeToElement(new { })) with { ProcessoId = cenario.Processo.Id }, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.PartesAlteradas.Should().BeEmpty();
        resultado.Value.Errors.Should().BeEmpty();
        await AfirmarDescarteSemGravacaoAsync(servicos);
    }

    [Fact]
    public async Task Analisar_DescritivoSomenteDeLeituraAlterado_NaoMostraParteAlterada()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        ServicosDoCongelamentoDeTeste servicos = cenario.Servicos;
        servicos.Repositorio.ObterComConfiguracaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        IEsquemaDoDocumentoDaConfiguracao esquema = EsquemaComDescritivos();
        servicos.Comparacao = ComparacaoComBase(esquema, """{"distribuicaoVagas":[{"ofertaCursoCodigo":"CURSO","cursoNome":"Anterior"}]}""");
        JsonElement documento = JsonSerializer.Deserialize<JsonElement>("""{"distribuicaoVagas":[{"ofertaCursoCodigo":"CURSO","cursoNome":"Atual"}]}""");
        Result<AnaliseDaRetificacaoDto> resultado = await Criar(servicos, esquema).AnalisarAsync(Consulta(documento) with { ProcessoId = cenario.Processo.Id }, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.PartesAlteradas.Should().BeEmpty();
        await AfirmarDescarteSemGravacaoAsync(servicos);
    }

    [Fact]
    public async Task Analisar_CronogramaEVagasAlterados_MostraAsDuasPartes()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        ServicosDoCongelamentoDeTeste servicos = cenario.Servicos;
        servicos.Repositorio.ObterComConfiguracaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        IEsquemaDoDocumentoDaConfiguracao esquema = EsquemaComDescritivos();
        const string anterior = """{"cronograma":{"fases":[{"chave":"fase","tipoFaseCodigo":"A"}]},"distribuicaoVagas":[{"ofertaCursoCodigo":"A"}]}""";
        servicos.Comparacao = ComparacaoComBase(esquema, anterior);
        JsonElement documento = JsonSerializer.Deserialize<JsonElement>(anterior.Replace("\"A\"", "\"B\"", StringComparison.Ordinal));
        Result<AnaliseDaRetificacaoDto> resultado = await Criar(servicos, esquema).AnalisarAsync(Consulta(documento) with { ProcessoId = cenario.Processo.Id }, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.PartesAlteradas.Select(parte => parte.Nome).Should().Equal("Cronograma", "Distribuição de vagas");
        await AfirmarDescarteSemGravacaoAsync(servicos);
    }

    [Fact]
    public async Task Analisar_TrocaDaOrdemPorPreenchimento_RetornaUmaParte()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        ServicosDoCongelamentoDeTeste servicos = cenario.Servicos;
        servicos.Repositorio.ObterComConfiguracaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        IEsquemaDoDocumentoDaConfiguracao esquema = EsquemaDaTroca();
        servicos.Comparacao = ComparacaoComBase(esquema, """{"ordemDeRemanejamento":{"destinoFinalCodigo":"AC"}}""");
        JsonElement documento = JsonSerializer.Deserialize<JsonElement>("""{"preenchimentoDasVagas":{"codigo":"AC"}}""");
        Result<AnaliseDaRetificacaoDto> resultado = await Criar(servicos, esquema).AnalisarAsync(Consulta(documento) with { ProcessoId = cenario.Processo.Id }, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.PartesAlteradas.Select(parte => (parte.Codigo, parte.Nome, parte.Ponteiro)).Should().Equal(("preenchimento_das_vagas", "Preenchimento das vagas", "/preenchimentoDasVagas"));
    }

    private static IEsquemaDoDocumentoDaConfiguracao EsquemaDaTroca()
    {
        IEsquemaDoDocumentoDaConfiguracao esquema = Substitute.For<IEsquemaDoDocumentoDaConfiguracao>();
        esquema.Forma.Returns(FormaDeTeste.Objeto(new() { ["ordemDeRemanejamento"] = FormaDeTeste.Objeto(new() { ["destinoFinalCodigo"] = FormaDeTeste.Valor() }), ["preenchimentoDasVagas"] = FormaDeTeste.Objeto(new() { ["codigo"] = FormaDeTeste.Valor() }) }));
        esquema.Avaliar(Arg.Any<JsonObject>()).Returns([]);
        return esquema;
    }

    private static IEsquemaDoDocumentoDaConfiguracao EsquemaComDescritivos()
    {
        IEsquemaDoDocumentoDaConfiguracao esquema = Substitute.For<IEsquemaDoDocumentoDaConfiguracao>();
        esquema.Forma.Returns(FormaDosDescritivosDeTeste.Documento());
        esquema.Avaliar(Arg.Any<JsonObject>()).Returns([]);
        return esquema;
    }

    private static ComparacaoComAVersaoBase ComparacaoComBase(IEsquemaDoDocumentoDaConfiguracao esquema, string json)
    {
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(_ => Result<JsonObject>.Success((JsonObject)JsonNode.Parse(json)!));
        return new(projecao, esquema);
    }

    private static async Task AfirmarDescarteSemGravacaoAsync(ServicosDoCongelamentoDeTeste servicos)
    {
        servicos.UnitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
        await servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync();
        await servicos.MotivosEscolhidos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!);
    }

    private static AnaliseDaRetificacao Criar(ServicosDoCongelamentoDeTeste servicos, IEsquemaDoDocumentoDaConfiguracao? esquema = null)
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        ConferenciaDaAnaliseDaRetificacao conferencia = new(servicos.Comparacao, servicos.LeituraDoInstante(), servicos.AtoEDocumento(), servicos.Repositorio, servicos.Aplicacao(), servicos.Conferencia(), servicos.AssinantesDasFasesNaAnalise());
        return new(servicos.Repositorio, verificador, servicos.UnitOfWork, servicos.LeituraDoPedido(esquema ?? ServicosDoCongelamentoDeTeste.EsquemaVazio()), servicos.LeituraDaBase(), conferencia);
    }

    private static AnalisarRetificacaoQuery Consulta(JsonElement documento) =>
        new(Guid.NewGuid(), PrecondicaoIfMatch.Curinga, documento, null, null, null, null);
}
