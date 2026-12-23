namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>
/// O ato da banca de recurso se resolve na versão vigente do processo: processo que não existe, sem versão vigente ou banca
/// que não julga recurso não têm ato; a configuração vigente que existe e não pode ser lida interrompe como erro.
/// </summary>
public sealed class ResolvedorDoAtoDaBancaDeRecursoTests
{
    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly FaseCronograma _fase = HomologacaoDasInscricoesDeTeste.FaseQueHomologaComRecurso(1);

    private Guid Banca(TipoDeBanca tipo) => _fase.BancasRequeridas.Single(banca => banca.Tipo.Codigo == tipo).Id;

    private VersaoConfiguracao Vigente()
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        DivulgacaoDeTeste.ConfigurarDivulgada(_processos, _codecs, versao, Configuracao([_fase]));
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
        return versao;
    }

    private Task<AtoAutorizadoDaBanca?> Resolver(TipoDeBanca tipo = TipoDeBanca.AnaliseDeRecursos) =>
        new ResolvedorDoAtoDaBancaDeRecurso(
                new ConfiguracaoVigenteDoProcesso(_processos, _codecs), new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo))
            .ResolverAsync(_processoId, _fase.Id, Banca(tipo), CancellationToken.None);

    [Fact(DisplayName = "resolve o ato da banca de recurso na versão vigente no instante do relógio")]
    public async Task BancaQueJulgaRecurso_ResolveOAto()
    {
        VersaoConfiguracao versao = Vigente();

        AtoAutorizadoDaBanca? ato = await Resolver();

        ato.Should().NotBeNull();
        ato!.VersaoConfiguracaoId.Should().Be(versao.Id);
        ato.Fase.Should().Be(new UnidadeDaFase(_fase.Id, UnidadesDeTeste.Ceps.OrigemId));
        ato.Vinculos.BancaId.Should().Be(Banca(TipoDeBanca.AnaliseDeRecursos));
        await _processos.Received(1).ObterVersaoVigenteAsync(_processoId, DivulgacaoDeTeste.DentroDoPeriodo, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "a banca da fase que não julga recurso não tem ato")]
    public async Task BancaQueNaoJulgaRecurso_SemAto()
    {
        Vigente();

        (await Resolver(TipoDeBanca.HomologacaoDasInscricoes)).Should().BeNull();
    }

    [Theory(DisplayName = "o processo que não existe e o sem versão vigente no instante não têm ato")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SemConfiguracaoVigente_SemAto(bool processoExiste)
    {
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);
        _processos.ExisteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(processoExiste);

        (await Resolver()).Should().BeNull();
    }

    [Fact(DisplayName = "a configuração vigente que existe e não pode ser lida interrompe como erro")]
    public async Task ConfiguracaoIlegivel_Propaga()
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
        _codecs.LeAVersao(Arg.Any<string>()).Returns(true);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Failure(new DomainError("EnvelopeCodec.ConteudoInvalido", "O conteúdo congelado não pôde ser lido.")));

        Func<Task> resolver = () => Resolver();

        (await resolver.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("EnvelopeCodec.ConteudoInvalido");
    }
}
