namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net.Http.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Chamada = Unifesspa.UniPlus.Ingresso.Domain.Entities.Chamada;
using Convocacao = Unifesspa.UniPlus.Ingresso.Domain.Entities.Convocacao;

internal sealed class RecursoSemBancaPeloEndpoint(
    HttpClient cliente, CenarioDasFormasDeEncaminhamento formas,
    CenarioDeDesignacaoParaAutorizacao processo, JulgamentoDeRecurso julgamento, string conta) : IAsyncDisposable
{
    internal Guid ProcessoId => processo.ProcessoId;
    internal Guid FaseId => formas.FaseId;
    internal Guid JulgamentoId => julgamento.Id;
    internal JulgamentoDeRecurso Julgamento => julgamento;
    internal Guid VersaoDaChamadaId => processo.VersaoId;
    // As bancas só de recurso julgam no lugar das que avaliaram.
    internal Guid BancaId => formas.BancaDeRecursos;
    internal Guid OutraBancaId => formas.OutraBancaDeRecursos!.Value;
    internal Guid BancaDeOutraAnaliseId => formas.PrimeiraDocumental;
    internal string Conta => conta;
    internal CenarioDeDesignacaoParaAutorizacao Processo => processo;
    internal VinculosDaBanca Banca => VinculosDaBanca.From(FaseId, BancaId).ValorEsperado();

    internal static async Task<RecursoSemBancaPeloEndpoint> CriarAsync(CascadingFixture fixture, bool comBancasCompostas = true, bool impedeQuemAvaliou = false)
    {
        HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento formas = await CenarioDasFormasDeEncaminhamento.CriarAsync(
            fixture, cliente, duasBancasDeRecurso: true, impedeQuemAvaliou: impedeQuemAvaliou);
        CenarioDeDesignacaoParaAutorizacao processo = await CenarioDeDesignacaoParaAutorizacao.SobrePublicadoAsync(
            formas.CriarContexto(), formas.ProcessoId, 3650);
        if (comBancasCompostas)
        {
            await ComporAsync(processo, formas.BancaDeRecursos);
            await ComporAsync(processo, formas.OutraBancaDeRecursos!.Value);
        }

        JulgamentoDeRecurso julgamento = await AbrirJulgamentoAsync(fixture, processo);
        string conta = await formas.ContaComAsync(PermissaoSelecao.BancasIndicar);
        return new(cliente, formas, processo, julgamento, conta);
    }

    internal Task ComporBancaAsync() => ComporAsync(processo, BancaId);

    internal async Task AvaliadaPorAsync(DesignacaoNaBanca quem)
    {
        Convocacao convocacao = await processo.Contexto.Set<Convocacao>()
            .SingleAsync(item => item.ChamadaId == julgamento.ChamadaId && item.InscricaoId == julgamento.InscricaoId);
        VinculosDaBanca documental = VinculosDaBanca.From(FaseId, formas.PrimeiraDocumental).ValorEsperado();
        DesignacaoNaBanca avaliadora = await processo.DesignarAsync(documental, quem.Pessoa with { }, FuncaoNaBanca.Integrante);
        await EncaminhamentosDeTeste.AvaliadaPorAsync(
            processo, new(convocacao.Id, convocacao.InscricaoId, "AC"), julgamento.ChamadaId, avaliadora, documental.BancaId);
    }

    internal Task<string> ContaComAsync(params PermissaoSelecao[] permissoes) => formas.ContaComAsync(permissoes);

    internal Task<DesignacaoNaBanca> IntegranteAsync() => processo.Contexto.Set<DesignacaoNaBanca>()
        .SingleAsync(item => item.BancaId == BancaId && item.FuncaoNaBanca == FuncaoNaBanca.Integrante && item.Titularidade == TitularidadeNaBanca.Titular);

    internal Task<HttpResponseMessage> RegistrarSubstituicaoAsync(DesignacaoNaBanca titular, DesignacaoNaBanca suplente, string por) =>
        formas.EnviarAsync(HttpMethod.Post, $"/api/selecao/processos-seletivos/{ProcessoId}/fases/{FaseId}/bancas/{BancaId}/substituicoes", por,
            pedido =>
            {
                pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
                pedido.Content = JsonContent.Create(new
                {
                    designacaoSubstituidaId = titular.Id,
                    designacaoSubstitutaId = suplente.Id,
                    inicio = DateTimeOffset.UtcNow.AddMinutes(-1),
                    fim = DateTimeOffset.UtcNow.AddHours(1),
                    motivo = "Motivo fictício",
                });
            });

    private static async Task ComporAsync(CenarioDeDesignacaoParaAutorizacao processo, Guid bancaId)
    {
        VinculosDaBanca banca = VinculosDaBanca.From(processo.Banca.FaseId, bancaId).ValorEsperado();
        await processo.DesignarAsync(banca, new(TestAuthHandler.DefaultIssuer, $"presidencia-{Guid.NewGuid():N}"), FuncaoNaBanca.Presidencia);
        await processo.DesignarAsync(banca, new(TestAuthHandler.DefaultIssuer, $"vice-{Guid.NewGuid():N}"), FuncaoNaBanca.VicePresidencia);
        await processo.DesignarAsync(banca, new(TestAuthHandler.DefaultIssuer, $"integrante-{Guid.NewGuid():N}"), FuncaoNaBanca.Integrante);
    }

    private static async Task<JulgamentoDeRecurso> AbrirJulgamentoAsync(CascadingFixture fixture, CenarioDeDesignacaoParaAutorizacao processo)
    {
        Chamada chamada = ProcessoComHabilitacaoDeTeste.NovaChamada(processo.ProcessoId, processo.VersaoId, "fase", 1);
        processo.Contexto.Set<Chamada>().Add(chamada);
        await processo.Contexto.SaveChangesAsync();
        DecisaoContestada decisao = await JulgamentoComRecursoNoBanco.DecisaoDaFaseAsync(processo, TipoMotivoDeDecisao.AnaliseDocumental, chamada.Id);
        JulgamentoDeRecurso julgamento = await JulgamentoComRecursoNoBanco.GravarContraAsync(
            fixture.Factory.Services, processo, PersonasDeTeste.FernandaDrumond, DateTimeOffset.UtcNow.AddHours(-1), decisao);
        // A chamada já está gravada: sem incluir a convocação, o contexto a trataria como alteração de uma linha que não existe.
        processo.Contexto.Add(chamada.Convocar(
            julgamento.InscricaoId, 1, ProcessoComHabilitacaoDeTeste.Grupo(Guid.CreateVersion7(), "AC"), TipoDaConvocacao.Vaga));
        await processo.Contexto.SaveChangesAsync();
        return julgamento;
    }

    internal Task RetificarAsync() => formas.RetificarAsync();

    internal Task<HttpResponseMessage> ListarAsync(Guid? faseId = null, string? por = null) => formas.ConsultarAsync(
        $"/api/selecao/processos-seletivos/{ProcessoId}/fases/{faseId ?? FaseId}/recursos-sem-banca?include_total=true", por ?? Conta);

    internal Task<string> ContaDeOutraUnidadeAsync() => formas.ContaNaUnidadeAsync(UnidadesDeTeste.Cga, PermissaoSelecao.BancasIndicar);

    internal Task DefinirModoAsync(FormaDeEncaminhamento modo) => formas.DefinirNoBancoAsync(modo);

    internal Task<JulgamentoDeRecurso> GravarForaDeChamadaAsync(CascadingFixture fixture) =>
        JulgamentoComRecursoNoBanco.GravarAsync(fixture.Factory.Services, processo, PersonasDeTeste.KevinCarvalho, DateTimeOffset.UtcNow.AddHours(-1));

    internal async Task EncerrarBancaAsync()
    {
        await using UniPlusDbContext banco = formas.CriarContexto();
        CadastroDaBancaRepository cadastros = new(banco);
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada((await cadastros.ObterBancaAsync(ProcessoId, BancaId, default))!);
        cadastro.Encerrar(new(TestAuthHandler.DefaultIssuer, Conta), DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        cadastros.Adicionar(cadastro);
        await banco.SaveChangesAsync();
    }

    internal Task<HttpResponseMessage> IndicarAsync(Guid banca, string? chave = null, Guid? julgamentoId = null, string? por = null) =>
        EnviarAsync("indicacoes-de-banca", new { bancaId = banca }, chave, julgamentoId, por);

    internal Task<HttpResponseMessage> EncaminharAsync(string? chave = null) => EnviarAsync("encaminhamentos", null, chave, null, null);

    internal Task<HttpResponseMessage> SemChaveAsync() => formas.EnviarAsync(HttpMethod.Post,
        $"/api/selecao/processos-seletivos/{ProcessoId}/julgamentos-de-recurso/{JulgamentoId}/indicacoes-de-banca",
        Conta, pedido => pedido.Content = JsonContent.Create(new { bancaId = BancaId }));

    internal Task<HttpResponseMessage> EnviarAsync(string operacao, object? corpo, string? chave, Guid? julgamentoId, string? por) =>
        formas.EnviarAsync(HttpMethod.Post, $"/api/selecao/processos-seletivos/{ProcessoId}/julgamentos-de-recurso/{julgamentoId ?? JulgamentoId}/{operacao}",
            por ?? Conta, pedido =>
            {
                pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
                if (corpo is not null) { pedido.Content = JsonContent.Create(corpo); }
            });

    internal async Task<JulgamentoDeRecurso> GravadoAsync()
    {
        await using UniPlusDbContext banco = formas.CriarContexto();
        return await banco.JulgamentosDeRecurso.AsNoTracking().Include(static item => item.Encaminhamentos)
            .SingleAsync(item => item.Id == JulgamentoId);
    }

    internal async Task<string[]> DadosProtegidosAsync()
    {
        await using UniPlusDbContext banco = formas.CriarContexto();
        string[] contas = await banco.Set<DesignacaoNaBanca>().AsNoTracking()
            .Where(item => item.BancaId == BancaId || item.BancaId == OutraBancaId)
            .Select(item => item.Pessoa.ContaId).ToArrayAsync();
        string numero = await banco.ComprovantesInscricao.AsNoTracking()
            .Where(item => item.InscricaoId == julgamento.InscricaoId && item.ConvocacaoId == null)
            .Select(item => item.NumeroInscricao).SingleAsync();
        return [.. contas, numero, julgamento.InscricaoId.ToString()];
    }

    public async ValueTask DisposeAsync()
    {
        cliente.Dispose();
        await processo.DisposeAsync();
    }
}
