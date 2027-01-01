namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ParidadeDaAnaliseDaRetificacaoTests
{
    [Fact]
    public async Task Analisar_ProtecaoDaConfiguracaoRecusada_DevolveAsMesmasCausasDoEnvio()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComTipoDaExigenciaPendente();
        await ConferirParidadeAsync(cenario, "{}", [], "ProcessoSeletivo.TipoDocumentoComProtecaoPendente");
    }

    [Fact]
    public async Task Analisar_ConfiguracaoInaptaPorPrazoDeFormulario_DevolveAsMesmasCausasDoEnvio()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single(f => f.ColetaInscricao);
        cenario.Processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.DeclararPrazoDeEnvio(new(fase.Inicio, fase.Fim!.Value.AddHours(-1)));
        await ConferirParidadeAsync(cenario, "{}", [], "FormularioProcesso.PrazoMenorQueInscricao");
    }

    [Fact]
    public async Task Analisar_EixoDoDadoColetadoAlterado_DevolveAsMesmasCausasDoEnvio()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado(new SituacaoDoDadoCitado { DominioCongelado = TipoDoDado.Opcao });
        await ConferirParidadeAsync(cenario, "{}", [], DadoCitadoDeTeste.CodigoDaRecusaDoEixoAlterado);
    }

    [Fact]
    public async Task Analisar_CicloNovoSemPreliminar_DevolveAsMesmasCausasDoEnvio()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComPreliminarPublicadoEDefinitivoPendente();
        CicloNovoNoPedido[] ciclos = [new("fase", null, "RESULTADO_PROVA", "DEFINITIVO")];
        await ConferirParidadeAsync(cenario, "{}", ciclos, "Retificacao.CicloNovoDeItemSemPreliminarAberto");
    }

    [Fact]
    public async Task Analisar_ConfiguracaoECicloRecusados_DevolveAsCausasNaOrdemDoEnvio()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComTipoDaExigenciaPendente();
        cenario.ComPreliminarPublicadoEDefinitivoPendente();
        CicloNovoNoPedido[] ciclos = [new("fase", null, "RESULTADO_PROVA", "DEFINITIVO")];
        await ConferirParidadeAsync(cenario, "{}", ciclos, "ProcessoSeletivo.TipoDocumentoComProtecaoPendente");
    }

    [Fact]
    public async Task Analisar_TipoUnicoDoAtoTambemDeclaradoNoProduto_DevolveAMesmaCausaDoEnvio()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        ServicosDoCongelamentoDeTeste servicos = cenario.Servicos;
        TipoAtoPublicadoView tipo = new(FasesDoCronogramaDeTeste.AtoDaClassificacao, "Resultado", true, true, false, true);
        servicos.TiposDeAto.ObterVigenteAsync(tipo.Codigo, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(tipo);
        servicos.TiposDeAto.ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns([tipo]);
        await ConferirTipoUnicoAsync(cenario, tipo.Codigo);
    }

    private static async Task ConferirTipoUnicoAsync(CenarioDeRetificacaoPublicada cenario, string codigo)
    {
        ServicosDoCongelamentoDeTeste servicos = cenario.Servicos;
        servicos.Repositorio.ObterComConfiguracaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        RetificarProcessoSeletivoCommand comando = Comando(cenario.Processo.Id, "{}", []) with { Ato = PublicacaoDeTeste.NovoAto() with { TipoAtoCodigo = codigo } };
        (Result envio, _) = await servicos.RetificarAsync(comando);
        Result<AnaliseDaRetificacaoDto> analise = await Criar(servicos).AnalisarAsync(Consulta(comando), CancellationToken.None);
        envio.Errors.Should().Contain(e => e.Error.Code == "ProcessoSeletivo.TipoDeAtoUnicoDeclaradoMaisDeUmaVez");
        analise.Value!.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(envio.Errors.Select(e => (e.Field, e.Error.Code)));
    }

    [Fact]
    public async Task Analisar_TerminoDaInscricaoAntecipado_DevolveAsMesmasCausasDoEnvio()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComCronogramaPublicado([.. cenario.Processo.CronogramaFases.Select(FasesDoCronogramaDeTeste.CopiaDaFase)]);
        const string documento = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-20T00:00:00Z"}]}}""";
        JsonObject anterior = (JsonObject)JsonNode.Parse(documento.Replace("2026-01-20", "2026-01-31", StringComparison.Ordinal))!;
        await ConferirParidadeComPrazosAsync(cenario, documento, anterior);
    }

    private static async Task ConferirParidadeComPrazosAsync(CenarioDeRetificacaoPublicada cenario, string documento, JsonObject anterior)
    {
        ServicosDoCongelamentoDeTeste servicos = cenario.Servicos;
        servicos.Repositorio.ObterComConfiguracaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        RetificarProcessoSeletivoCommand comando = Comando(cenario.Processo.Id, documento, []);
        IEsquemaDoDocumentoDaConfiguracao esquema = EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave();
        (Result envio, _) = await servicos.RetificarAsync(comando, esquema, anterior);
        Result<AnaliseDaRetificacaoDto> analise = await Criar(servicos, esquema).AnalisarAsync(Consulta(comando), CancellationToken.None);
        envio.Errors.Should().Contain(e => e.Error.Code == "Retificacao.TerminoDaInscricaoAntecipado");
        analise.Value!.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(envio.Errors.Select(e => (e.Field, e.Error.Code)));
        analise.Value.PartesAlteradas.Select(p => p.Nome).Should().Equal("Cronograma");
    }

    private static async Task ConferirParidadeAsync(CenarioDeRetificacaoPublicada cenario, string documento,
        IReadOnlyList<CicloNovoNoPedido?> ciclos, string codigoEsperado)
    {
        ServicosDoCongelamentoDeTeste servicos = cenario.Servicos;
        servicos.Repositorio.ObterComConfiguracaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        RetificarProcessoSeletivoCommand comando = Comando(cenario.Processo.Id, documento, ciclos);
        (Result envio, _) = await servicos.RetificarAsync(comando);
        servicos.UnitOfWork.ClearReceivedCalls();
        servicos.MotivosEscolhidos.ClearReceivedCalls();
        Result<AnaliseDaRetificacaoDto> analise = await Criar(servicos).AnalisarAsync(Consulta(comando), CancellationToken.None);
        envio.Errors.Should().Contain(e => e.Error.Code == codigoEsperado);
        analise.IsSuccess.Should().BeTrue();
        analise.Value!.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(envio.Errors.Select(e => (e.Field, e.Error.Code)));
        await AfirmarDescarteAsync(servicos);
    }

    private static async Task AfirmarDescarteAsync(ServicosDoCongelamentoDeTeste servicos)
    {
        servicos.UnitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
        await servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync();
        await servicos.MotivosEscolhidos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!);
    }

    private static RetificarProcessoSeletivoCommand Comando(Guid id, string documento, IReadOnlyList<CicloNovoNoPedido?> ciclos) =>
        new(id, PrecondicaoIfMatch.Curinga, documento, "Correção do prazo",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), PublicacaoDeTeste.NovoAto(), ciclos);

    private static AnalisarRetificacaoQuery Consulta(RetificarProcessoSeletivoCommand comando) =>
        new(comando.ProcessoSeletivoId, comando.Precondicao, JsonSerializer.Deserialize<JsonElement>(comando.Configuracao!),
            comando.CiclosNovos, comando.Edital.PeriodoInscricaoInicio, comando.Edital.PeriodoInscricaoFim, comando.Ato!.TipoAtoCodigo);

    private static AnaliseDaRetificacao Criar(ServicosDoCongelamentoDeTeste servicos, IEsquemaDoDocumentoDaConfiguracao? esquema = null)
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        ConferenciaDaAnaliseDaRetificacao conferencia = new(servicos.Comparacao, servicos.LeituraDoInstante(), servicos.AtoEDocumento(), servicos.Repositorio, servicos.Aplicacao(), servicos.Conferencia(), servicos.AssinantesDasFasesNaAnalise());
        return new(servicos.Repositorio, verificador, servicos.UnitOfWork, servicos.LeituraDoPedido(esquema ?? ServicosDoCongelamentoDeTeste.EsquemaVazio()), servicos.LeituraDaBase(), conferencia);
    }
}
