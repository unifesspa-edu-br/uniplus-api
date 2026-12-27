namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Um recurso contra o resultado publicado de quem não enviou documentos.</summary>
internal sealed class CenarioDaFaltaDeEnvioPelaApi(CascadingFixture fixture, CenarioDeDesignacaoParaAutorizacao processo) : IAsyncDisposable
{
    internal CenarioDeDesignacaoParaAutorizacao Processo { get; } = processo;
    internal VinculosDaBanca Banca { get; private set; } = null!;
    internal JulgamentoDeRecurso Julgamento { get; private set; } = null!;
    internal DesignacaoNaBanca Pessoa { get; private set; } = null!;
    internal Guid MotivoId { get; private set; }
    internal string Rota => PassosDaChamadaContestadaDeTeste.RotaDoJulgamento(Processo.ProcessoId, Banca, Julgamento.Id);

    internal static async Task<CenarioDaFaltaDeEnvioPelaApi> CriarAsync(CascadingFixture fixture)
    {
        CenarioDeDesignacaoParaAutorizacao processo = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => CenarioDeDesignacaoParaAutorizacao.CriarContexto(fixture.ConnectionString), 3650,
            declararNoProcesso: DeclararRecurso, regrasDaFase: (DecisaoPorUmaSoPessoaEndpointTests.UmaSoPessoaDecide(), null));
        CenarioDaFaltaDeEnvioPelaApi cenario = new(fixture, processo);
        await cenario.PrepararAsync();
        return cenario;
    }

    private static void DeclararRecurso(ProcessoSeletivo processo)
    {
        PassosDaChamadaContestadaDeTeste.DeclararORecursoDaEtapa(processo, TipoMotivoDeDecisao.AnaliseDocumental);
        BancaRequerida banca = processo.CronogramaFases.Single().BancasRequeridas
            .Single(static item => item.Tipo.Codigo == TipoDeBanca.AnaliseDeRecursos);
        banca.DeclararDistribuicaoDosCadastros(null, "ESCOLHA_DO_AVALIADOR", "banca de recursos").IsSuccess.Should().BeTrue();
    }

    private async Task PrepararAsync()
    {
        Banca = await Processo.BancaDeRecursoAsync();
        await GravarResultadoERecursoAsync();
        await DesignarAsync();
    }

    private async Task GravarResultadoERecursoAsync()
    {
        Guid inscricao = await InscreverAsync();
        Unifesspa.UniPlus.Ingresso.Domain.Entities.Chamada chamada = ProcessoComHabilitacaoDeTeste.NovaChamada(Processo.ProcessoId, Processo.VersaoId, "fase", 1);
        Guid convocacao = (await ProcessoComHabilitacaoDeTeste.GravarChamadaAsync(
            Processo.Contexto, chamada, () => ProcessoComHabilitacaoDeTeste.Grupo(Guid.CreateVersion7(), "AC"), [inscricao])).Single();
        (EtapaProcesso etapa, IdentidadeDoItemDoEdital item) = await PassosDaChamadaContestadaDeTeste.ItemComRecursoAsync(Processo);
        DecisaoContestada contestada = DecisaoContestada.Criar(LugarDaDecisao.DaEtapa(etapa.Id), TipoMotivoDeDecisao.AnaliseDocumental, null, chamada.Id);
        (JulgamentoDeRecurso julgamento, Guid ato) = await JulgamentoComRecursoNoBanco.GravarDaInscricaoAsync(
            fixture.Factory.Services, Processo, inscricao, (contestada, item), Banca.BancaId);
        Julgamento = julgamento;
        Processo.Contexto.Add(ResultadoDaAvaliacao.DeQuemNaoEnviou(ato, new(convocacao, inscricao, "AC")));
        await Processo.Contexto.SaveChangesAsync();
        await GravarMotivoAsync(etapa.Id);
    }

    private async Task<Guid> InscreverAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, Processo.ProcessoId);
        ComprovanteInscricao comprovante = CenarioDaInscricaoGravada.Enviar(inscricao, Guid.NewGuid().ToString("N")[..12]).ValorEsperado();
        await escopo.ServiceProvider.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await escopo.ServiceProvider.GetRequiredService<IComprovanteDaInscricaoRepository>().AdicionarComprovanteAsync(comprovante);
        await escopo.ServiceProvider.GetRequiredService<Unifesspa.UniPlus.Infrastructure.Core.Persistence.UniPlusDbContext>().SaveChangesAsync();
        return inscricao.Id;
    }

    private async Task GravarMotivoAsync(Guid etapa)
    {
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.AnaliseDocumental.Codigo(),
            $"FALTA_{Guid.NewGuid():N}".ToUpperInvariant(), "Falta de envio", "SEM_ENVIO", SentidoDoMotivo.Desfavoravel)).ValorEsperado();
        Processo.Contexto.Add(motivo);
        await Processo.Contexto.SaveChangesAsync();
        await Processo.Contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.motivos_de_decisao_do_processo (id, processo_seletivo_id, motivo_de_decisao_origem_id, tipo, codigo, descricao,
                subclassificacao, sentido, etapa_processo_id, versao_do_edital_de_entrada, created_at)
            SELECT {Guid.CreateVersion7()}, {Processo.ProcessoId}, id, tipo, codigo, descricao, subclassificacao, sentido, {etapa}, 1, now()
            FROM selecao.motivos_de_decisao WHERE id = {motivo.Id}
            """);
        MotivoId = motivo.Id;
    }

    private async Task DesignarAsync()
    {
        string conta = $"recurso.{Guid.NewGuid():N}";
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
            fixture.Factory.Services, conta, UnidadesDeTeste.Ceps.OrigemId, CenarioDaVotacaoPelaApi.PermissaoDeJulgar);
        await Processo.DesignarAsync(Banca, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, $"presidencia.{Guid.NewGuid():N}"), FuncaoNaBanca.Presidencia);
        await Processo.DesignarAsync(Banca, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, $"vice.{Guid.NewGuid():N}"), FuncaoNaBanca.VicePresidencia);
        Pessoa = await Processo.DesignarAsync(Banca, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, conta), FuncaoNaBanca.Integrante);
    }

    internal async Task<HttpResponseMessage> EnviarAsync(string caminho, object corpo)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = PassosDaChamadaContestadaDeTeste.Pedido(HttpMethod.Post, $"{Rota}/{caminho}", Pessoa.Pessoa.ContaId);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = System.Net.Http.Json.JsonContent.Create(corpo);
        return await cliente.SendAsync(pedido);
    }

    internal async Task<JulgamentoDeRecurso> LerAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return (await escopo.ServiceProvider.GetRequiredService<IJulgamentosDeRecurso>().ObterAsync(Processo.ProcessoId, Banca.BancaId, Julgamento.Id))!;
    }

    public ValueTask DisposeAsync() => Processo.DisposeAsync();
}
