namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class LeituraDosProcessosDasInscricoesTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ler_InscricoesEmDoisProcessos_LeCadaVersaoUmaVez(bool comVersaoAnterior)
    {
        ProcessoPublicadoParaOPeriodoDeTeste primeiro = new();
        ProcessoPublicadoParaOPeriodoDeTeste segundo = new();
        (ICertameDivulgadoRepository certames, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) =
            ProcessoPublicadoParaOPeriodoDeTeste.Repositorios(primeiro, segundo);
        VersaoConfiguracao anterior = ApoioDaListaDeInscricoes.NovaVersao(primeiro.ProcessoId);
        PrepararAnterior(processos, codecs, anterior);
        Inscricao[] inscricoes = Inscricoes(primeiro, segundo, comVersaoAnterior ? anterior.Id : primeiro.Versao.Id);
        ApoioDaListaDeInscricoes apoio = new(new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo));
        LeituraDosProcessosDasInscricoes resultado = await apoio.Processos(certames, processos, codecs)
            .LerAsync(inscricoes.Select(ApoioDaListaDeInscricoes.Leitura), CancellationToken.None);
        resultado.Situacoes.Should().HaveCount(2);
        await ConferirChamadasAsync(processos, codecs, primeiro, segundo, anterior, comVersaoAnterior);
    }

    [Fact]
    public async Task Ler_VersaoAtualIlegivel_NaoConsultaNemReconstruiNovamente()
    {
        ProcessoPublicadoParaOPeriodoDeTeste processo = new() { VersaoLegivel = false };
        (ICertameDivulgadoRepository certames, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) =
            ProcessoPublicadoParaOPeriodoDeTeste.Repositorios(processo);
        ApoioDaListaDeInscricoes apoio = new(new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo));
        Inscricao inscricao = ApoioDaListaDeInscricoes.ComOpcoes(PersonasDeTeste.FernandaDrumond, processo.ProcessoId, processo.Versao.Id, null, null);
        LeituraDosProcessosDasInscricoes resultado = await apoio.Processos(certames, processos, codecs)
            .LerAsync([ApoioDaListaDeInscricoes.Leitura(inscricao)], CancellationToken.None);
        resultado.Situacoes[processo.ProcessoId].MotivoDoFechamento.Should().Be(MotivoDasInscricoesFechadas.PeriodoNaoConfirmado);
        resultado.Ofertas.Should().BeEmpty();
        apoio.Logger.Registros.Should().ContainSingle();
        codecs.DidNotReceive().Reidratar(processo.Versao);
        await processos.DidNotReceiveWithAnyArgs().ObterVersoesPorIdsAsync(default!, default);
    }

    [Fact]
    public async Task Ler_SemVersaoAtual_LeOfertasDaVersaoDaInscricao()
    {
        Guid processoId = Guid.NewGuid();
        VersaoConfiguracao versao = ApoioDaListaDeInscricoes.NovaVersao(processoId);
        IProcessoSeletivoRepository processos = ApoioDaListaDeInscricoes.ProcessosComVersoes([versao]);
        IRegistroCodecsEnvelope codecs = ApoioDaListaDeInscricoes.RegistroDas((versao, ApoioDaListaDeInscricoes.EnvelopeComOfertas()));
        ApoioDaListaDeInscricoes apoio = new(new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo));
        Inscricao inscricao = ApoioDaListaDeInscricoes.ComOpcoes(PersonasDeTeste.FernandaDrumond, processoId, versao.Id, null, null);
        LeituraDosProcessosDasInscricoes resultado = await apoio.Processos(ApoioDaListaDeInscricoes.CertamesDivulgados(), processos, codecs)
            .LerAsync([ApoioDaListaDeInscricoes.Leitura(inscricao)], CancellationToken.None);
        resultado.Situacoes[processoId].Nome.Should().BeNull();
        resultado.Situacoes[processoId].MotivoDoFechamento.Should().Be(MotivoDasInscricoesFechadas.PeriodoNaoConfirmado);
        resultado.Ofertas.Should().ContainKey((processoId, versao.Id));
        codecs.Received(1).Reidratar(versao);
    }

    private static void PrepararAnterior(IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs, VersaoConfiguracao anterior)
    {
        ApoioDaListaDeInscricoes.PrepararVersoes(processos, [anterior]);
        codecs.Reidratar(anterior).Returns(Unifesspa.UniPlus.Kernel.Results.Result<EnvelopeReidratado>.Success(
            ApoioDaListaDeInscricoes.EnvelopeComOfertas()));
    }

    private static Inscricao[] Inscricoes(ProcessoPublicadoParaOPeriodoDeTeste primeiro, ProcessoPublicadoParaOPeriodoDeTeste segundo, Guid versao) =>
    [
        ApoioDaListaDeInscricoes.ComOpcoes(PersonasDeTeste.FernandaDrumond, primeiro.ProcessoId, primeiro.Versao.Id, null, null),
        ApoioDaListaDeInscricoes.ComOpcoes(PersonasDeTeste.FernandaDrumond, primeiro.ProcessoId, versao, null, null),
        ApoioDaListaDeInscricoes.ComOpcoes(PersonasDeTeste.FernandaDrumond, segundo.ProcessoId, segundo.Versao.Id, null, null),
    ];

    private static async Task ConferirChamadasAsync(IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs,
        ProcessoPublicadoParaOPeriodoDeTeste primeiro, ProcessoPublicadoParaOPeriodoDeTeste segundo, VersaoConfiguracao anterior, bool comAnterior)
    {
        await processos.Received(1).ObterVersaoAtualAsync(primeiro.ProcessoId, Arg.Any<CancellationToken>());
        await processos.Received(1).ObterVersaoAtualAsync(segundo.ProcessoId, Arg.Any<CancellationToken>());
        await processos.DidNotReceiveWithAnyArgs().ObterVersoesAsync(default, default);
        await processos.Received(comAnterior ? 1 : 0).ObterVersoesPorIdsAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(anterior.Id)), Arg.Any<CancellationToken>());
        await processos.Received(comAnterior ? 1 : 0).ObterVersoesPorIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        codecs.Received(1).Reidratar(primeiro.Versao);
        codecs.Received(1).Reidratar(segundo.Versao);
        codecs.Received(comAnterior ? 1 : 0).Reidratar(anterior);
    }
}
