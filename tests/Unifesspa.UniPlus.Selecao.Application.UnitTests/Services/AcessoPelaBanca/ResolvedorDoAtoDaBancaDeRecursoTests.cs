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
/// Os atos das bancas de recurso se resolvem na versão vigente do processo, com as bancas que ainda têm recurso pendente: sem
/// versão vigente não há ato, e a configuração vigente que não pode ser lida é devolvida como falha.
/// </summary>
public sealed class ResolvedorDoAtoDaBancaDeRecursoTests
{
    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly IJulgamentosDeRecurso _julgamentos = Substitute.For<IJulgamentosDeRecurso>();
    private readonly FaseCronograma _fase = HomologacaoDasInscricoesDeTeste.FaseQueHomologaComRecurso(1);

    public ResolvedorDoAtoDaBancaDeRecursoTests() => ComRecursoPendente();

    private Guid Banca(TipoDeBanca tipo) => _fase.BancasRequeridas.Single(banca => banca.Tipo.Codigo == tipo).Id;

    private void ComRecursoPendente(params Guid[] bancas) =>
        _julgamentos.ListarBancasComRecursoPendenteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(bancas.ToHashSet());

    private VersaoConfiguracao Vigente()
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        DivulgacaoDeTeste.ConfigurarDivulgada(_processos, _codecs, versao, Configuracao([_fase]));
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
        return versao;
    }

    private Task<Result<IReadOnlyList<ContextoDoAtoDaBanca>>> ContextosAsync() =>
        new ResolvedorDoAtoDaBancaDeRecurso(
                new ConfiguracaoVigenteDoProcesso(_processos, _codecs), _julgamentos, new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo))
            .ContextosAsync(_processoId, CancellationToken.None);

    [Fact(DisplayName = "resolve o ato da banca de recurso na versão vigente no instante do relógio")]
    public async Task BancaQueJulgaRecurso_ResolveOAto()
    {
        VersaoConfiguracao versao = Vigente();

        ContextoDoAtoDaBanca contexto = (await ContextosAsync()).Value!.Should().ContainSingle().Subject;

        contexto.Ato.VersaoConfiguracaoId.Should().Be(versao.Id);
        contexto.Ato.Fase.Should().Be(new UnidadeDaFase(_fase.Id, UnidadesDeTeste.Ceps.OrigemId));
        contexto.Ato.Vinculos.BancaId.Should().Be(Banca(TipoDeBanca.AnaliseDeRecursos));
        await _processos.Received(1).ObterVersaoVigenteAsync(_processoId, DivulgacaoDeTeste.DentroDoPeriodo, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "a banca que ainda tem recurso pendente do processo também tem ato")]
    public async Task BancaComRecursoPendente_TambemTemAto()
    {
        Vigente();
        ComRecursoPendente(Banca(TipoDeBanca.HomologacaoDasInscricoes));

        Result<IReadOnlyList<ContextoDoAtoDaBanca>> contextos = await ContextosAsync();

        contextos.Value!.Select(static contexto => contexto.Ato.Vinculos.BancaId).Should()
            .BeEquivalentTo([Banca(TipoDeBanca.AnaliseDeRecursos), Banca(TipoDeBanca.HomologacaoDasInscricoes)]);
    }

    [Fact(DisplayName = "o processo sem versão vigente no instante não tem ato, mesmo com recurso pendente")]
    public async Task SemVersaoVigente_Vazio()
    {
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);
        _processos.ExisteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(true);
        ComRecursoPendente(Banca(TipoDeBanca.AnaliseDeRecursos));

        Result<IReadOnlyList<ContextoDoAtoDaBanca>> contextos = await ContextosAsync();

        contextos.IsSuccess.Should().BeTrue();
        contextos.Value.Should().BeEmpty();
    }

    [Fact(DisplayName = "a configuração vigente que existe e não pode ser lida é devolvida como falha")]
    public async Task ConfiguracaoIlegivel_DevolveAFalha()
    {
        DomainError ilegivel = new("EnvelopeCodec.ConteudoInvalido", "O conteúdo congelado não pôde ser lido.");
        VersaoConfiguracao versao = Vigente();
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Failure(ilegivel));

        (await ContextosAsync()).Error.Should().Be(ilegivel);
    }
}
