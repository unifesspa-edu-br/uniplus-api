namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PercursoDoRecursoDaHabilitacaoTests(CascadingFixture fixture)
{
    private const string NaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";

    [Theory]
    [InlineData(TipoMotivoDeDecisao.Heteroidentificacao)]
    [InlineData(TipoMotivoDeDecisao.AvaliacaoBiopsicossocial)]
    public async Task Julgar_QuemAvaliouSubstituido_RegistraVotosEDecisao(TipoMotivoDeDecisao materia)
    {
        await using CenarioDoRecursoDeQuemFaltou baseDoRecurso = await CenarioDoRecursoDeQuemFaltou.CriarAsync(
            fixture, materia, bancaDeRecurso: true, comporJulgadoras: false);
        (DesignacaoNaBanca avaliadora, Guid motivo) = await RegistrarAvaliacaoAsync(baseDoRecurso);
        CenarioDaVotacaoPelaApi cenario = await PrepararJulgamentoAsync(baseDoRecurso);
        await JulgarAsync(cenario, avaliadora, motivo);
    }

    private async Task<CenarioDaVotacaoPelaApi> PrepararJulgamentoAsync(CenarioDoRecursoDeQuemFaltou baseDoRecurso)
    {
        baseDoRecurso.Avaliacao.ParecerVigenteId.Should().NotBeNull();
        await baseDoRecurso.PublicarParecerERecorrerAsync(baseDoRecurso.Avaliacao.ParecerVigenteId.GetValueOrDefault());
        JulgamentoDeRecurso julgamento = await baseDoRecurso.GravadoAsync();
        julgamento.Encaminhamentos.Should().BeEmpty();
        CenarioDaVotacaoPelaApi cenario = await DoJulgamentoAsync(fixture, baseDoRecurso.Processo,
            baseDoRecurso.BancaDeRecurso(baseDoRecurso.Julgadoras[0]), julgamento);
        await ConferirEncaminhamentoAsync(baseDoRecurso, cenario.Banca);
        return cenario;
    }

    private async Task JulgarAsync(CenarioDaVotacaoPelaApi cenario, DesignacaoNaBanca avaliadora, Guid motivo)
    {
        Guid proposta = await cenario.PropostaRegistradaAsync(cenario.Presidencia);
        await cenario.RevogarAsync(cenario.Integrante);
        DesignacaoNaBanca quemAvaliou = await cenario.IncluirNaBancaAsync(avaliadora.Pessoa);
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, quemAvaliou.Pessoa.ContaId,
            UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.RecursosJulgar.Codigo);
        await ConferirImpedimentoAsync(cenario, quemAvaliou, proposta);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        await cenario.SubstituirAsync(quemAvaliou, suplente);
        await DecidirAsync(cenario, suplente, proposta, motivo);
        await ConferirDecisaoAsync(cenario, suplente, proposta);
    }

    private async Task<(DesignacaoNaBanca Avaliadora, Guid MotivoId)> RegistrarAvaliacaoAsync(CenarioDoRecursoDeQuemFaltou cenario)
    {
        DesignacaoNaBanca presidencia = await cenario.Processo.DesignarAsync(cenario.BancaAvaliadora,
            new("emissor", $"avaliadora-{Guid.NewGuid():N}"), FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca integrante = await cenario.Processo.DesignarAsync(cenario.BancaAvaliadora,
            new("emissor", $"integrante-{Guid.NewGuid():N}"), FuncaoNaBanca.Integrante);
        MotivoDeDecisao motivo = await cenario.OferecerMotivoAsync("PARECER", "A condição declarada não foi confirmada.");
        Guid comprovante = await cenario.Processo.Contexto.Set<ComprovanteInscricao>().Where(item => item.InscricaoId == cenario.InscricaoId)
            .Select(static item => item.Id).SingleAsync();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        VotacaoDaChamadaDeTeste votacao = new(cenario.Processo.Contexto, escopo.ServiceProvider.GetRequiredService<ICifradorDoParecer>(), integrante, motivo.Id);
        await votacao.RegistrarAsync(cenario.Avaliacao, presidencia, comprovante, "9.2");
        await cenario.Processo.Contexto.SaveChangesAsync();
        return (integrante, motivo.Id);
    }

    private static async Task ConferirEncaminhamentoAsync(CenarioDoRecursoDeQuemFaltou cenario, VinculosDaBanca banca)
    {
        await cenario.DefinirAutomaticoAsync();
        await cenario.EncaminharAsync();
        Guid destino = (await cenario.GravadoAsync()).Encaminhamentos.Should().ContainSingle().Which.BancaId;
        destino.Should().Be(banca.BancaId).And.NotBe(cenario.BancaAvaliadoraId);
    }

    private static async Task ConferirImpedimentoAsync(CenarioDaVotacaoPelaApi cenario, DesignacaoNaBanca quemAvaliou, Guid proposta)
    {
        await ExigirRecusaAsync(cenario.VotarAsync(quemAvaliou, proposta, "DESFAVORAVEL"), HttpStatusCode.NotFound, NaoEncontrado);
        await ExigirRecusaAsync(cenario.VotarAsync(cenario.Vice, proposta, "DESFAVORAVEL"), HttpStatusCode.NotFound, NaoEncontrado);
        await ExigirRecusaAsync(cenario.EncerrarAsync(cenario.Presidencia, proposta), HttpStatusCode.NotFound, NaoEncontrado);
        (await cenario.PropostaGravadaAsync()).Votos.Should().BeEmpty();
    }

    private static async Task DecidirAsync(CenarioDaVotacaoPelaApi cenario, DesignacaoNaBanca suplente, Guid proposta, Guid motivo)
    {
        await LerAsync(cenario.VotarAsync(cenario.Presidencia, proposta, "DESFAVORAVEL"), HttpStatusCode.Created);
        await LerAsync(cenario.VotarAsync(cenario.Vice, proposta, "DESFAVORAVEL"), HttpStatusCode.Created);
        await LerAsync(cenario.VotarAsync(suplente, proposta, "DESFAVORAVEL"), HttpStatusCode.Created);
        await LerAsync(cenario.EncerrarAsync(cenario.Presidencia, proposta), HttpStatusCode.Created);
        await LerAsync(cenario.DecidirAsync(cenario.Presidencia, proposta, motivo), HttpStatusCode.Created);
    }

    private static async Task ConferirDecisaoAsync(CenarioDaVotacaoPelaApi cenario, DesignacaoNaBanca suplente, Guid proposta)
    {
        JulgamentoDeRecurso julgamento = await cenario.JulgamentoGravadoAsync();
        DecisaoDeRecurso decisao = julgamento.Decisao.Should().BeOfType<DecisaoDeRecurso>().Which;
        decisao.PropostaId.Should().Be(proposta);
        decisao.DecididaPorContaId.Should().Be(cenario.Presidencia.Pessoa.ContaId);
        PropostaDoJulgamento gravada = julgamento.PropostaAtual.Should().BeOfType<PropostaDoJulgamento>().Which;
        gravada.Votos.Select(static voto => voto.DesignacaoDeQuemVotouId).Should().BeEquivalentTo(
            [cenario.Presidencia.Id, cenario.Vice.Id, suplente.Id]);
        gravada.Votos.Should().OnlyContain(static voto => voto.Sentido == SentidoDoMotivo.Desfavoravel);
    }
}
