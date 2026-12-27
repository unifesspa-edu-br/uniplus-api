namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

[Trait("Category", "Integration")]
public sealed class JulgamentoParaEncaminharNoBancoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact]
    public async Task ObterParaEncaminharAsync_SemEncaminhamento_DevolveJulgamentoRastreado()
    {
        CenarioDoJulgamentoEmCurso cenario = await CriarAsync();
        RecursoApresentado recurso = cenario.Apresentado;
        JulgamentoDeRecurso aberto = JulgamentoDeRecurso.Abrir(recurso.ProcessoSeletivoId, recurso.InscricaoId, recurso.Decisoes[0].Decisao, DateTimeOffset.UnixEpoch);
        aberto.Receber(recurso.Decisoes[0]);
        await cenario.AdicionarAsync(aberto);
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        JulgamentoDeRecurso julgamento = await ObterAsync(cenario, contexto, aberto.Id);
        julgamento.Recursos.Should().ContainSingle();
        julgamento.Encaminhamentos.Should().BeEmpty();
        contexto.Entry(julgamento).State.Should().Be(EntityState.Unchanged);
    }

    [Fact]
    public async Task ObterParaEncaminharAsync_JaEncaminhado_DevolveRecursosEEncaminhamento()
    {
        CenarioDoJulgamentoEmCurso cenario = await CriarAsync();
        Guid id = await cenario.AbrirAsync();
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        JulgamentoDeRecurso julgamento = await ObterAsync(cenario, contexto, id);
        julgamento.Recursos.Should().ContainSingle();
        julgamento.Encaminhamentos.Should().ContainSingle().Which.BancaId.Should().Be(cenario.BancaId);
    }

    [Fact]
    public async Task ObterParaEncaminharAsync_ComProposta_DevolvePropostaSemVotos()
    {
        CenarioDoJulgamentoEmCurso cenario = await CriarAsync();
        Guid id = await cenario.AbrirAsync();
        await cenario.PraticarAsync(id, cenario.Propor);
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Presidencia, SentidoDoMotivo.Favoravel));
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        JulgamentoDeRecurso julgamento = await ObterAsync(cenario, contexto, id);
        PropostaDoJulgamento proposta = julgamento.Propostas.Should().ContainSingle().Subject;
        proposta.Id.Should().Be(julgamento.PropostaAtual!.Id);
        proposta.Invoking(static item => item.ItemMelhora).Should().Throw<InvalidOperationException>();
        proposta.Votos.Should().BeEmpty();
        proposta.Votacao.Should().BeNull();
        proposta.Devolucao.Should().BeNull();
    }

    [Fact]
    public async Task ObterParaEncaminharAsync_Decidido_DevolveDecisaoSemDecifrar()
    {
        CenarioDoJulgamentoEmCurso cenario = await CriarAsync();
        Guid id = await cenario.AbrirEDecidirAsync();
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        JulgamentoDeRecurso julgamento = await ObterAsync(cenario, contexto, id);
        Assert.NotNull(julgamento.Decisao);
        julgamento.Decisao.Invoking(static decisao => decisao.Sentido).Should().Throw<InvalidOperationException>();
        julgamento.Propostas.Should().ContainSingle().Which.Votacao.Should().BeNull();
    }

    [Fact]
    public async Task ObterParaEncaminharAsync_ComDevolucao_NaoCarregaDevolucaoNemVotos()
    {
        CenarioDoJulgamentoEmCurso cenario = await CriarAsync();
        Guid id = await cenario.AbrirAsync();
        await cenario.PraticarAsync(id, cenario.Propor);
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Presidencia, SentidoDoMotivo.Favoravel));
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Integrante, SentidoDoMotivo.Favoravel));
        await cenario.PraticarAsync(id, cenario.Devolver);
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        JulgamentoDeRecurso julgamento = await ObterAsync(cenario, contexto, id);
        PropostaDoJulgamento proposta = julgamento.Propostas.Should().ContainSingle().Subject;
        proposta.Devolucao.Should().BeNull();
        proposta.Votos.Should().BeEmpty();
    }

    [Fact]
    public async Task ObterParaEncaminharAsync_Inexistente_DevolveNulo()
    {
        CenarioDoJulgamentoEmCurso cenario = await CriarAsync();
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        (await cenario.Repositorio(contexto).ObterParaEncaminharAsync(cenario.Apresentado.ProcessoSeletivoId, Guid.CreateVersion7())).Should().BeNull();
    }

    [Fact]
    public async Task ObterParaEncaminharAsync_DeOutroProcesso_DevolveNulo()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        JulgamentosDeRecursoRepository repositorio = new(contexto, fixture.Encryption, fixture.BlindIndex);
        (await repositorio.ObterParaEncaminharAsync(cenario.Identificadores["processo"], cenario.Identificadores["julgamentoDeOutroProcesso"]))
            .Should().BeNull();
    }

    [Fact]
    public async Task ObterParaEncaminharAsync_AoEncaminharEGravar_IncluiQuemIndicou()
    {
        CenarioDoJulgamentoEmCurso cenario = await CriarAsync();
        Guid id = await cenario.AbrirAsync();
        await cenario.PraticarAsync(id, cenario.Propor);
        await EncaminharEGravarAsync(cenario, id);
        await using UniPlusDbContext leitura = cenario.CriarContexto();
        JulgamentoDeRecurso gravado = await ObterAsync(cenario, leitura, id);
        gravado.Encaminhamentos.Should().HaveCount(2);
        EncaminhamentoDoRecurso novo = gravado.Encaminhamentos.Single(static encaminhamento => encaminhamento.Numero == 2);
        (novo.IndicadoPorEmissor, novo.IndicadoPorContaId).Should().Be((cenario.Presidencia.Pessoa.Emissor, cenario.Presidencia.Pessoa.ContaId));
    }

    private Task<CenarioDoJulgamentoEmCurso> CriarAsync() => CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.AnaliseDocumental);

    private static async Task EncaminharEGravarAsync(CenarioDoJulgamentoEmCurso cenario, Guid id)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        JulgamentoDeRecurso julgamento = await ObterAsync(cenario, contexto, id);
        EncaminhamentoDoRecurso anterior = julgamento.Encaminhamentos.Single();
        julgamento.Encaminhar(cenario.BancaId, anterior.VersaoRegenteId, anterior.EncaminhadoEm, cenario.Presidencia.Pessoa).IsSuccess.Should().BeTrue();
        await cenario.Repositorio(contexto).PrepararGravacaoAsync(julgamento);
        await contexto.SaveChangesAsync();
    }

    private static async Task<JulgamentoDeRecurso> ObterAsync(CenarioDoJulgamentoEmCurso cenario, UniPlusDbContext contexto, Guid id) =>
        (await cenario.Repositorio(contexto).ObterParaEncaminharAsync(cenario.Apresentado.ProcessoSeletivoId, id))!;
}
