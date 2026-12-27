namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DestinoForaDeChamadaTests
{
    private static readonly DateTimeOffset Instante = RecursoContraAClassificacaoDoPsr.Fim;
    private readonly CenarioDoEncaminhamento _cenario = new();

    [Fact]
    public void VersaoDoUltimoPrazo_ComInicioIgual_DesempataPeloIdentificador()
    {
        Guid menor = Guid.CreateVersion7(Instante);
        Guid maior = Guid.CreateVersion7(Instante.AddDays(1));
        JulgamentoDeRecurso julgamento = _cenario.Aberto();
        DecisaoContestadaNoRecurso primeira = _cenario.NoPrazo(julgamento, Instante, maior);
        DecisaoContestadaNoRecurso segunda = _cenario.NoPrazo(julgamento, Instante, menor);
        julgamento.Receber(primeira);
        julgamento.Receber(segunda);
        Dictionary<Guid, PrazoDaDecisaoRecorrida> prazos = new()
        {
            [primeira.Id] = new(Instante, Instante.AddDays(1), maior),
            [segunda.Id] = new(Instante, Instante.AddDays(2), menor),
        };

        DestinoForaDeChamada.VersaoDoUltimoPrazo(julgamento, prazos).Should().Be(maior);
    }

    [Fact]
    public void VersaoDoUltimoPrazo_ComInicioPosterior_EscolheAVersaoDoUltimoInicio()
    {
        JulgamentoDeRecurso julgamento = _cenario.Aberto();
        DecisaoContestadaNoRecurso anterior = _cenario.NoPrazo(julgamento, Instante, Guid.CreateVersion7());
        DecisaoContestadaNoRecurso posterior = _cenario.NoPrazo(julgamento, Instante, Guid.CreateVersion7());
        julgamento.Receber(posterior);
        julgamento.Receber(anterior);
        Guid versao = Guid.CreateVersion7();
        Dictionary<Guid, PrazoDaDecisaoRecorrida> prazos = new()
        {
            [anterior.Id] = new(Instante, Instante.AddDays(10), Guid.CreateVersion7()),
            [posterior.Id] = new(Instante.AddDays(1), Instante.AddDays(2), versao),
        };

        DestinoForaDeChamada.VersaoDoUltimoPrazo(julgamento, prazos).Should().Be(versao);
    }

    [Fact]
    public async Task LerVigenteAsync_SemVersaoVigente_NaoTemBancaPossivel()
    {
        JulgamentoDeRecurso julgamento = _cenario.Aberto();
        _cenario.Processos.ExisteAsync(julgamento.ProcessoSeletivoId, Arg.Any<CancellationToken>()).Returns(true);
        DestinoForaDeChamada destino = CriarDestino();

        ConfiguracaoPublicada? vigente = await destino.LerVigenteAsync(julgamento.ProcessoSeletivoId, Instante, CancellationToken.None);

        vigente.Should().BeNull();
        DestinoForaDeChamada.BancasPossiveis(julgamento, vigente).Should().BeEmpty();
    }

    [Fact]
    public async Task LerVigenteAsync_ComVersaoIlegivel_LancaExcecao()
    {
        JulgamentoDeRecurso julgamento = _cenario.Aberto();
        VersaoConfiguracao ilegivel = VersaoConfiguracao.Abrir(
            julgamento.ProcessoSeletivoId, new([1], "versão que não existe", PerfilCanonicoV1.Instancia.Algoritmo, new string('a', 64)),
            Guid.CreateVersion7(), "usuario-ficticio", RecursoContraAClassificacaoDoPsr.PublicadoEm);
        _cenario.Processos.ObterVersaoVigenteAsync(julgamento.ProcessoSeletivoId, Instante, Arg.Any<CancellationToken>()).Returns(ilegivel);
        DestinoForaDeChamada destino = CriarDestino();

        await destino.Awaiting(item => item.LerVigenteAsync(julgamento.ProcessoSeletivoId, Instante, CancellationToken.None))
            .Should().ThrowAsync<InvalidOperationException>();
    }

    private DestinoForaDeChamada CriarDestino() =>
        new(Substitute.For<IPrazoDeRecursoRepository>(), new ConfiguracaoVigenteDoProcesso(_cenario.Processos, new EnvelopeCodec()));
}
