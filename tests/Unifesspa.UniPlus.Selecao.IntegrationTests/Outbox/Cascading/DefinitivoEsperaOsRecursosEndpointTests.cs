namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O resultado definitivo espera o fim do prazo de recurso e o julgamento dos recursos contra o preliminar, pelos endpoints no
/// host real.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class DefinitivoEsperaOsRecursosEndpointTests(CascadingFixture fixture)
{
    private const string PrazoAberto = "uniplus.selecao.ato_do_processo.prazo_de_recurso_aberto";
    private const string SemPrazoRegistrado = "uniplus.selecao.ato_do_processo.prazo_de_recurso_nao_registrado";

    private const string SemJulgamento = "uniplus.selecao.ato_do_processo.recursos_sem_julgamento";

    [Fact(DisplayName = "A recusa não registra nem devolve o nome e o número de inscrição")]
    public async Task RecursoPendente_RecusaSemIdentificarAPessoa()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(RecursoPendente_RecusaSemIdentificarAPessoa));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        InscricaoDoRecurso inscricao = await GravarRecursoAsync(processo);
        LogsCapturados registros = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = fixture.Factory.WithWebHostBuilder(
            builder => builder.ConfigureTestServices(servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(new FabricaCapturadora(registros)))));
        using HttpClient cliente = host.CreateClient();
        using HttpResponseMessage resposta = await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            cliente, processo.ProcessoId, processo.Itens.DefinitivoDaFase, await processo.DocumentoDoItemAsync());
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        corpo.Should().Contain(SemJulgamento).And.NotContain(inscricao.Numero).And.NotContain(PersonasDeTeste.NomeFernandaDrumond);
        string.Join('\n', registros.Mensagens).Should().NotContain(inscricao.Numero).And.NotContain(PersonasDeTeste.NomeFernandaDrumond);
    }

    [Fact(DisplayName = "O recurso julgado libera a publicação do definitivo depois dos prazos")]
    public async Task RecursoJulgado_DepoisDosPrazos_LiberaODefinitivo()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(RecursoJulgado_DepoisDosPrazos_LiberaODefinitivo));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        await GravarRecursoAsync(processo);
        await GravarJulgamentoDecididoAsync(processo);
        Guid definitivo = await processo.PublicarDepoisDosPrazosDeRecursoAsync(processo.Itens.DefinitivoDaFase);

        await ConferirPublicadoAsync(processo, definitivo);
    }

    [Fact(DisplayName = "O recurso fora do prazo é recusado e não impede o definitivo")]
    public async Task RecursoForaDoPrazo_Recusado_LiberaODefinitivo()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(RecursoForaDoPrazo_Recusado_LiberaODefinitivo));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        await using HostComRelogioAdiantavel depois = new(processo.Api);
        await depois.AvancarAteOFimDosPrazosAsync(processo.ProcessoId);
        await ExigirRecusaForaDoPrazoAsync(processo);
        ProcessoComResultadosPreliminares adiante = processo.Por(depois.Client);
        Guid definitivo = await adiante.PublicarOItemAsync(processo.Itens.DefinitivoDaFase);

        await ConferirPublicadoAsync(adiante, definitivo);
    }

    [Theory(DisplayName = "O recurso sem julgamento impede o definitivo da fase e o da etapa de classificação, durante e depois do prazo")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecursoSemJulgamento_ImpedeODefinitivo(bool daEtapa)
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(
            fixture, nameof(RecursoSemJulgamento_ImpedeODefinitivo), ajustar: daEtapa ? ComRecursoContraAEtapa : null);
        (Guid preliminar, Guid definitivo) = daEtapa
            ? (processo.Itens.PreliminarDaEtapa, processo.Itens.DefinitivoDaEtapa)
            : (processo.Itens.PreliminarDaFase, processo.Itens.DefinitivoDaFase);
        await processo.PublicarOItemAsync(preliminar);
        await GravarRecursoAsync(processo);
        await ExigirRecusasAsync(processo, definitivo, PrazoAberto, SemJulgamento);
        await using HostComRelogioAdiantavel depois = new(processo.Api);
        await depois.AvancarAteOFimDosPrazosAsync(processo.ProcessoId);

        await ExigirRecusasAsync(processo.Por(depois.Client), definitivo, SemJulgamento);
    }

    [Fact(DisplayName = "O definitivo que sai sem cálculo não grava o julgamento do recurso, e a decisão continua sem aparecer")]
    public async Task DefinitivoSemCalculo_NaoGravaOJulgamento()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(DefinitivoSemCalculo_NaoGravaOJulgamento));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        CenarioDoJulgamentoEmCurso recurso = await GravarRecursoJulgadoAsync(processo);
        await using HostComRelogioAdiantavel depois = new(processo.Api);
        await depois.AvancarAteOFimDosPrazosAsync(processo.ProcessoId);

        await processo.Por(depois.Client).PublicarOItemAsync(processo.Itens.DefinitivoDaFase);

        await ExigirSemDecisaoPublicadaAsync(processo, recurso);
    }

    [Fact(DisplayName = "A correção do definitivo já publicado passa mesmo com recurso sem julgamento")]
    public async Task CorrecaoDoDefinitivoPublicado_PassaComRecursoSemJulgamento()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(CorrecaoDoDefinitivoPublicado_PassaComRecursoSemJulgamento));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        await using HostComRelogioAdiantavel depois = new(processo.Api);
        await depois.AvancarAteOFimDosPrazosAsync(processo.ProcessoId);
        ProcessoComResultadosPreliminares adiante = processo.Por(depois.Client);
        Guid definitivo = await adiante.PublicarOItemAsync(processo.Itens.DefinitivoDaFase);
        await GravarRecursoAsync(processo);

        using HttpResponseMessage correcao = await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            adiante.Client, processo.ProcessoId, processo.Itens.DefinitivoDaFase, await processo.DocumentoDoItemAsync(),
            new(AtoCorrigidoId: definitivo, Motivo: "Nome de uma pessoa fictícia corrigido."));

        correcao.StatusCode.Should().Be(HttpStatusCode.Created, await correcao.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "A publicação do definitivo que chega durante a apresentação de um recurso espera por ela e o conta")]
    public async Task PublicacaoDuranteAApresentacao_ContaORecurso()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(PublicacaoDuranteAApresentacao_ContaORecurso));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        await using HostComRelogioAdiantavel depois = new(processo.Api);
        await depois.AvancarAteOFimDosPrazosAsync(processo.ProcessoId);
        await using AsyncServiceScope apresentacao = processo.Api.Services.CreateAsyncScope();
        UniPlusDbContext banco = apresentacao.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await ApresentarSemConfirmarAsync(apresentacao.ServiceProvider, processo.ProcessoId);

        Task publicacao = ExigirRecusasAsync(processo.Por(depois.Client), processo.Itens.DefinitivoDaFase, SemJulgamento);
        await SessaoEsperandoBloqueio.AguardarPorQuemRetemAsync(
            banco.Database.GetConnectionString()!, ApoioDoBloqueioDaBanca.PidDoBackend(banco));
        await transacao.CommitAsync();

        await publicacao;
    }

    [Fact(DisplayName = "Do preliminar ao definitivo: recusa com o prazo de recurso aberto e aceita depois do fim dele")]
    public async Task DoPreliminarAoDefinitivo()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(DoPreliminarAoDefinitivo));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        await ExigirRecusasAsync(processo, processo.Itens.DefinitivoDaFase, PrazoAberto);
        Guid definitivo = await processo.PublicarDepoisDosPrazosDeRecursoAsync(processo.Itens.DefinitivoDaFase);

        await ConferirPublicadoAsync(processo, definitivo);
    }

    [Fact(DisplayName = "O preliminar sem prazo registrado impede o definitivo até a retificação pedir novo preliminar e o prazo dele acabar")]
    public async Task PreliminarSemPrazoRegistrado_ExigeNovoPreliminar()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(PreliminarSemPrazoRegistrado_ExigeNovoPreliminar));
        Guid primeiro = await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        await ApagarOPrazoAsync(processo);
        await ExigirRecusasAsync(processo, processo.Itens.DefinitivoDaFase, SemPrazoRegistrado);
        await ProcessoComCicloNovoAberto.Sobre(processo, primeiro).RetificarDeclarandoOCicloNovoAsync("001/2026-R1");
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        Guid definitivo = await processo.PublicarDepoisDosPrazosDeRecursoAsync(processo.Itens.DefinitivoDaFase);

        await ConferirPublicadoAsync(processo, definitivo);
    }

    // Grava o recurso já julgado, pelo domínio, sobre o prazo que o preliminar abriu.
    private static async Task<CenarioDoJulgamentoEmCurso> GravarRecursoJulgadoAsync(ProcessoComResultadosPreliminares processo)
    {
        await using AsyncServiceScope escopo = processo.Api.Services.CreateAsyncScope();
        CenarioDoJulgamentoEmCurso recurso = await GravarCenarioDoRecursoAsync(processo, escopo.ServiceProvider);
        await recurso.AbrirEDecidirAsync();
        return recurso;
    }

    // O cenário usa os serviços recebidos enquanto é praticado: quem chama mantém o escopo aberto até o fim.
    internal static async Task<CenarioDoJulgamentoEmCurso> GravarCenarioDoRecursoAsync(
        ProcessoComResultadosPreliminares processo, IServiceProvider servicos)
    {
        UniPlusDbContext banco = servicos.GetRequiredService<UniPlusDbContext>();
        PrazoDeRecurso prazo = await banco.PrazosDeRecurso.AsNoTracking()
            .SingleAsync(prazo => prazo.ProcessoSeletivoId == processo.ProcessoId);
        InscricaoDoRecurso inscricao = await EnviarAInscricaoAsync(servicos, processo.ProcessoId);
        await banco.SaveChangesAsync();
        DbContextOptions<MonolitoDbContext> opcoes = servicos.GetRequiredService<DbContextOptions<MonolitoDbContext>>();
        CenarioDoJulgamentoEmCurso recurso = await CenarioDoJulgamentoEmCurso.CriarAsync(() => new MonolitoDbContext(opcoes),
            servicos.GetRequiredService<IUniPlusEncryptionService>(), servicos.GetRequiredService<IUniPlusBlindIndexService>(),
            prazo, inscricao, Guid.CreateVersion7());
        return recurso;
    }

    private static async Task ExigirSemDecisaoPublicadaAsync(ProcessoComResultadosPreliminares processo, CenarioDoJulgamentoEmCurso recurso)
    {
        await using AsyncServiceScope escopo = processo.Api.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        UniPlusDbContext banco = servicos.GetRequiredService<UniPlusDbContext>();
        (await banco.Set<JulgamentoDoDefinitivo>().AsNoTracking()
            .Where(julgamento => julgamento.ProcessoSeletivoId == processo.ProcessoId).ToListAsync()).Should().BeEmpty();
        JulgamentosDoDefinitivoRepository repositorio = new(banco,
            servicos.GetRequiredService<IUniPlusEncryptionService>(), servicos.GetRequiredService<IUniPlusBlindIndexService>());
        (await repositorio.ListarDecisoesPublicadasAsync(recurso.Apresentado.Id, [recurso.Apresentado.Decisoes[0].Id])).Should().BeEmpty();
    }

    private static async Task ExigirRecusasAsync(ProcessoComResultadosPreliminares processo, Guid definitivo, params string[] codigos)
    {
        using HttpResponseMessage resposta = await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            processo.Client, processo.ProcessoId, definitivo, await processo.DocumentoDoItemAsync());
        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        recusa.Codigos.Should().Equal(codigos);
        if (codigos.Contains(SemJulgamento))
        {
            recusa.Causas.Single(causa => causa.Codigo == SemJulgamento).Mensagem.Should().Be(
                "Falta julgar 1 recurso contra o resultado preliminar. O definitivo só pode ser publicado depois que ele for julgado.");
        }
    }

    private static OpcoesDoProcessoSeletivoPublicavel ComRecursoContraAEtapa(OpcoesDoProcessoSeletivoPublicavel opcoes) =>
        opcoes with { Complementar = DeclararRecursoContraAEtapa };

    // Sem recurso declarado na etapa, o preliminar dela não abre prazo e não há o que julgar.
    private static void DeclararRecursoContraAEtapa(ProcessoSeletivo processo)
    {
        EtapaProcesso etapa = processo.Etapas.Single(static declarada => declarada.Produtos.Count > 0);
        RegraRecursoFase daFase = processo.CronogramaFases.Select(static fase => fase.RegraRecurso).OfType<RegraRecursoFase>().Single();
        Guid preliminar = etapa.Produtos.Single(static produto => produto.Papel == PapelDaPublicacaoPrevista.Preliminar).Id;

        etapa.DefinirRecursos([RecursoDaEtapa.Criar(
            ReferenciaRegra.De(daFase.Regra.Codigo, daFase.Regra.Versao, daFase.Regra.Hash),
            ParametrosDoRecursoDeTeste.DeclaradosDe(daFase.Parametros),
            preliminar).Value!]).IsSuccess.Should().BeTrue();
    }

    internal static async Task ConferirPublicadoAsync(ProcessoComResultadosPreliminares processo, Guid definitivo)
    {
        JsonElement item = await PublicarProdutoDoEditalEndpointTests.ItemAsync(
            processo.Client, processo.ProcessoId, processo.Itens.DefinitivoDaFase);
        item.GetProperty("ato").GetProperty("id").GetGuid().Should().Be(definitivo);
    }

    private static async Task ExigirRecusaForaDoPrazoAsync(ProcessoComResultadosPreliminares processo)
    {
        await using AsyncServiceScope escopo = processo.Api.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        PrazoDeRecurso prazo = await banco.PrazosDeRecurso.AsNoTracking().SingleAsync(p => p.ProcessoSeletivoId == processo.ProcessoId);
        InscricaoDoRecurso inscricao = await EnviarAInscricaoAsync(escopo.ServiceProvider, processo.ProcessoId);
        await banco.SaveChangesAsync();
        Result<RecursoApresentado> resultado = RecursoApresentado.Apresentar(prazo, inscricao, CenarioDoRecursoGravado.Envio(), prazo.FimExclusivo);

        resultado.IsSuccess.Should().BeFalse();
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(RecursoErrorCodes.ForaDoPrazo);
        (await banco.RecursosApresentados.CountAsync(r => r.ProcessoSeletivoId == processo.ProcessoId)).Should().Be(0);
    }

    private static async Task GravarJulgamentoDecididoAsync(ProcessoComResultadosPreliminares processo)
    {
        await using AsyncServiceScope escopo = processo.Api.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DecisaoContestadaNoRecurso decisao = await banco.DecisoesRecorridas.AsNoTracking().SingleAsync(d => d.ProcessoSeletivoId == processo.ProcessoId);
        PrazoDeRecurso prazo = await banco.PrazosDeRecurso.AsNoTracking().SingleAsync(p => p.ProcessoSeletivoId == processo.ProcessoId);
        Dictionary<string, Guid> ids = IdentificadoresDoJulgamento(decisao, prazo);
        await GravarBancaAsync(banco, ids);
        await banco.Database.ExecuteSqlRawAsync(SqlDoJulgamento(ids));
    }

    private static Dictionary<string, Guid> IdentificadoresDoJulgamento(DecisaoContestadaNoRecurso decisao, PrazoDeRecurso prazo)
    {
        string[] nomes = ["banca", "designacao", "julgamento", "encaminhamento", "proposta", "votacao"];
        Dictionary<string, Guid> ids = nomes.ToDictionary(static nome => nome, static _ => Guid.CreateVersion7(), StringComparer.Ordinal);
        ids["processo"] = decisao.ProcessoSeletivoId;
        ids["inscricao"] = decisao.InscricaoId;
        ids["fase"] = decisao.TipoFaseOrigemId!.Value;
        ids["decisaoRecorrida"] = decisao.Id;
        ids["versao"] = prazo.VersaoConfiguracaoId;
        return ids;
    }

    private static async Task GravarBancaAsync(UniPlusDbContext banco, Dictionary<string, Guid> ids)
    {
        await banco.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar, filtro_de_modalidades_declarado)
            VALUES ({ids["banca"]}, {ids["processo"]}, 'banca_de_recurso', 'FASE', false);
            INSERT INTO selecao.designacoes_na_banca
                (id, banca_id, pessoa_emissor, pessoa_conta_id, titularidade, funcao_na_banca, vigente_de, created_at)
            VALUES ({ids["designacao"]}, {ids["banca"]}, 'emissor', 'conta', 'TITULAR', 'PRESIDENCIA', now(), now());
            UPDATE selecao.bancas SET retirada_na_versao = 1 WHERE id = {ids["banca"]};
            """);
    }

    private static string SqlDoJulgamento(Dictionary<string, Guid> ids) => string.Concat(new[]
    {
        LinhasDoJulgamento.Inserir("julgamentos_de_recurso", ids, "id={julgamento}; anterior_id=NULL"),
        LinhasDoJulgamento.Inserir("recursos_do_julgamento", ids, "julgamento_id={julgamento}; decisao_recorrida_id={decisaoRecorrida}"),
        LinhasDoJulgamento.Inserir("encaminhamentos_do_recurso", ids, "id={encaminhamento}; numero=1"),
        LinhasDoJulgamento.Inserir("propostas_do_julgamento", ids, "id={proposta}; numero=1"),
        LinhasDoJulgamento.Inserir("votos_do_julgamento", ids, "numero_no_lugar=1"),
        LinhasDoJulgamento.Inserir("votacoes_do_julgamento", ids, "id={votacao}; proposta_id={proposta}"),
        LinhasDoJulgamento.Inserir("decisoes_de_recurso", ids, "julgamento_id={julgamento}; proposta_id={proposta}; votacao_id={votacao}"),
    });

    // Grava a inscrição e o recurso sem passar pela API: o que se confere aqui é a publicação, não a apresentação do recurso.
    private static async Task<InscricaoDoRecurso> GravarRecursoAsync(ProcessoComResultadosPreliminares processo)
    {
        await using AsyncServiceScope escopo = processo.Api.Services.CreateAsyncScope();
        return await GravarRecursoAsync(escopo.ServiceProvider, processo.ProcessoId);
    }

    private static async Task<InscricaoDoRecurso> GravarRecursoAsync(IServiceProvider servicos, Guid processoId)
    {
        UniPlusDbContext banco = servicos.GetRequiredService<UniPlusDbContext>();
        PrazoDeRecurso prazo = await banco.PrazosDeRecurso.AsNoTracking()
            .SingleAsync(prazo => prazo.ProcessoSeletivoId == processoId);
        InscricaoDoRecurso inscricao = await EnviarAInscricaoAsync(servicos, processoId);
        RecursoApresentado recurso = RecursoApresentado.Criar(
            prazo, inscricao, CenarioDoRecursoGravado.Envio(), prazo.InicioDaContagem.AddSeconds(1));
        await servicos.GetRequiredService<IRecursosApresentados>().AdicionarAsync(recurso);
        await banco.SaveChangesAsync();
        return inscricao;
    }

    // Retém a mesma trava que a apresentação toma no processo, com o recurso gravado e ainda não confirmado.
    private static async Task<IDbContextTransaction> ApresentarSemConfirmarAsync(IServiceProvider servicos, Guid processoId)
    {
        IDbContextTransaction transacao = await servicos.GetRequiredService<UniPlusDbContext>().Database.BeginTransactionAsync();
        await servicos.GetRequiredService<IProcessoSeletivoRepository>().TravarParaLeituraAsync(processoId);
        await GravarRecursoAsync(servicos, processoId);
        return transacao;
    }

    private static async Task<InscricaoDoRecurso> EnviarAInscricaoAsync(IServiceProvider servicos, Guid processoId)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(
            PersonasDeTeste.FernandaDrumond, processoId, conta: $"conta-{Guid.NewGuid():N}");
        string numero = Guid.NewGuid().ToString("N")[..12];
        ComprovanteInscricao comprovante = CenarioDaInscricaoGravada.Enviar(inscricao, numero, ConteudoDaInscricao()).ValorEsperado();
        await servicos.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await servicos.GetRequiredService<IComprovanteDaInscricaoRepository>().AdicionarComprovanteAsync(comprovante);

        return new(inscricao.Id, numero, comprovante.Id);
    }

    private static ConteudoDoEnvio ConteudoDaInscricao() => new()
    {
        Respostas = CenarioDaInscricaoGravada.Respostas(
            ("NOME", PersonasDeTeste.NomeFernandaDrumond), ("DESEJA_NOME_SOCIAL", true),
            ("NOME_SOCIAL", PersonasDeTeste.NomeSocialFernandaDrumond)),
        Admitidas = ListagemDasInscricoesEnviadasTests.AdmitidasComNomeCivilESocial(),
        Derivados = CenarioDaInscricaoGravada.Respostas(("FAIXA_ETARIA", 25)),
    };

    // O prazo é somente de inserção: o gatilho fica suspenso só nesta transação, para reproduzir o preliminar publicado sem ele.
    private static async Task ApagarOPrazoAsync(ProcessoComResultadosPreliminares processo)
    {
        await using AsyncServiceScope escopo = processo.Api.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await banco.Database.BeginTransactionAsync();
        await banco.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
        await banco.Database.ExecuteSqlAsync($"DELETE FROM selecao.prazos_de_recurso WHERE processo_seletivo_id = {processo.ProcessoId}");
        await banco.Database.CommitTransactionAsync();
    }
}
