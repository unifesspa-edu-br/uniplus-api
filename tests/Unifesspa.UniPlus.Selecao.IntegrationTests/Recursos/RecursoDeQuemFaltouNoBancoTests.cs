namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ResultadosDasAvaliacoes;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RecursoDeQuemFaltouNoBancoTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Publicar_FaltaComPresencaDeOutraAvaliacao_BancoRecusa()
    {
        await using CenarioDoRecursoDeQuemFaltou primeiro = await CenarioDoRecursoDeQuemFaltou.CriarAsync(fixture, TipoMotivoDeDecisao.Heteroidentificacao);
        await using CenarioDoRecursoDeQuemFaltou outro = await CenarioDoRecursoDeQuemFaltou.CriarAsync(fixture, TipoMotivoDeDecisao.Heteroidentificacao);
        await outro.RegistrarAsync(SituacaoDaPresenca.Falta);
        AtoDoProcesso ato = (await PublicacaoDoPreliminarDeTeste.DaAvaliacaoAsync(primeiro.Processo, primeiro.Avaliacao)).Preliminar();
        ResultadoDaAvaliacao linha = ResultadoDaAvaliacao.DaFaltaVigente(ato.Id, primeiro.Avaliacao.Id, outro.UltimaPresenca);
        await RecusaDoResultadoDeTeste.ConferirRecusaAsync(() => PublicacaoDoPreliminarDeTeste.GravarAsync(primeiro.Processo, ato, linha),
            "ck_resultados_das_avaliacoes_presenca_vigente");
    }

    [Fact]
    public async Task Publicar_FaltaComRegistroAnterior_BancoRecusa()
    {
        await using CenarioDoRecursoDeQuemFaltou cenario = await CenarioDoRecursoDeQuemFaltou.CriarAsync(fixture, TipoMotivoDeDecisao.Heteroidentificacao);
        await cenario.RegistrarAsync(SituacaoDaPresenca.Falta);
        Guid anterior = cenario.UltimaPresenca;
        await cenario.RegistrarAsync(SituacaoDaPresenca.Presente);
        AtoDoProcesso ato = (await PublicacaoDoPreliminarDeTeste.DaAvaliacaoAsync(cenario.Processo, cenario.Avaliacao)).Preliminar();
        ResultadoDaAvaliacao linha = ResultadoDaAvaliacao.DaFaltaVigente(ato.Id, cenario.Avaliacao.Id, anterior);
        await RecusaDoResultadoDeTeste.ConferirRecusaAsync(() => PublicacaoDoPreliminarDeTeste.GravarAsync(cenario.Processo, ato, linha),
            "ck_resultados_das_avaliacoes_presenca_vigente");
    }

    [Fact(DisplayName = "A falta à heteroidentificação encaminha o recurso a uma banca de recurso")]
    public async Task Encaminhar_FaltaAHeteroidentificacao_EscolheBancaDeRecurso()
    {
        await using CenarioDoRecursoDeQuemFaltou cenario = await CenarioDoRecursoDeQuemFaltou.CriarAsync(fixture, TipoMotivoDeDecisao.Heteroidentificacao);
        await cenario.RegistrarAsync(SituacaoDaPresenca.Falta);
        await cenario.RecorrerAsync();
        await cenario.DefinirAutomaticoAsync();
        await cenario.EncaminharAsync();
        cenario.Julgadoras.Should().Contain((await cenario.GravadoAsync()).Encaminhamentos.Should().ContainSingle().Which.BancaId);
    }

    [Fact]
    public async Task Encaminhar_FaltaAAvaliacaoBiopsicossocial_ComBancaDeclarada_Encaminha()
    {
        await using CenarioDoRecursoDeQuemFaltou cenario = await CenarioDoRecursoDeQuemFaltou.CriarAsync(
            fixture, TipoMotivoDeDecisao.AvaliacaoBiopsicossocial, bancaDeRecurso: true);
        await cenario.RegistrarAsync(SituacaoDaPresenca.Falta);
        await cenario.RecorrerAsync();
        await cenario.DefinirAutomaticoAsync();
        await cenario.EncaminharAsync();
        (await cenario.GravadoAsync()).Encaminhamentos.Should().ContainSingle().Which.BancaId.Should().Be(cenario.Julgadoras.Single());
    }

    [Fact(DisplayName = "A falta à avaliação biopsicossocial deixa o recurso sem encaminhamento")]
    public async Task Encaminhar_FaltaAAvaliacaoBiopsicossocial_AguardaDestino()
    {
        await using CenarioDoRecursoDeQuemFaltou cenario = await CenarioDoRecursoDeQuemFaltou.CriarAsync(fixture, TipoMotivoDeDecisao.AvaliacaoBiopsicossocial);
        await cenario.RegistrarAsync(SituacaoDaPresenca.Falta);
        await cenario.RecorrerAsync();
        (await cenario.ParecerAsync()).Should().Be(ParecerDaDecisaoContestada.SemParecer);
        await cenario.DefinirAutomaticoAsync();
        (await cenario.SituacaoAsync()).Should().Be(SituacaoDoEncaminhamentoDaChamada.DestinoNaoDefinido);
        await cenario.EncaminharAsync();
        (await cenario.GravadoAsync()).Encaminhamentos.Should().BeEmpty();
    }

    [Fact(DisplayName = "A presença sem parecer deixa o recurso sem encaminhamento")]
    public async Task Encaminhar_PresencaSemParecer_AguardaDestino()
    {
        await using CenarioDoRecursoDeQuemFaltou cenario = await CenarioDoRecursoDeQuemFaltou.CriarAsync(fixture, TipoMotivoDeDecisao.AvaliacaoBiopsicossocial);
        await cenario.RegistrarAsync(SituacaoDaPresenca.Presente);
        await cenario.RecorrerAsync();
        (await cenario.ParecerAsync()).Should().Be(ParecerDaDecisaoContestada.Desconhecido);
        await cenario.DefinirAutomaticoAsync();
        (await cenario.SituacaoAsync()).Should().Be(SituacaoDoEncaminhamentoDaChamada.SemBancaApta);
        await cenario.EncaminharAsync();
        (await cenario.GravadoAsync()).Encaminhamentos.Should().BeEmpty();
    }

    [Fact(DisplayName = "A correção da falta para presença deixa o parecer desconhecido")]
    public async Task LerParecer_FaltaCorrigidaParaPresenca_DevolveDesconhecido()
    {
        await using CenarioDoRecursoDeQuemFaltou cenario = await CenarioDoRecursoDeQuemFaltou.CriarAsync(fixture, TipoMotivoDeDecisao.AvaliacaoBiopsicossocial);
        await cenario.RegistrarAsync(SituacaoDaPresenca.Falta);
        await cenario.RegistrarAsync(SituacaoDaPresenca.Presente);
        await cenario.RecorrerAsync();
        (await cenario.ParecerAsync()).Should().Be(ParecerDaDecisaoContestada.Desconhecido);
    }
}
