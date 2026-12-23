namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ManifestacoesDeInteresse;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>
/// Um processo publicado com uma fase organizada em chamadas e outra não, e os prazos guardados em memória. O instante do
/// pedido é <see cref="Agora"/>.
/// </summary>
internal sealed class CenarioDoPrazoDaManifestacao
{
    internal const string Conta = "conta-ficticia";
    internal static readonly DateTimeOffset Agora = CenarioDosProdutosPrevistos.Agora;

    private readonly CenarioDosProdutosPrevistos _publicado = new();
    private readonly IUnidadeDaFaseNaVersaoVigente _fases = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
    private readonly IResolvedorFusoInstitucional _fusos = Substitute.For<IResolvedorFusoInstitucional>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();

    internal CenarioDoPrazoDaManifestacao(ManifestacaoDeInteresse? declaracao = ManifestacaoDeInteresse.UmaVez)
    {
        _publicado.Manifestacao = declaracao;
        _publicado.Cronograma([FaseComChamadas, FaseSemChamadas]);
        _fases.DaFaseAsync(ProcessoId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(static chamada => new UnidadeDaFase(chamada.ArgAt<Guid>(1), Guid.NewGuid()));
        Verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        _fusos.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.Utc));
        _usuario.UserId.Returns(Conta);
        Relogio.GetUtcNow().Returns(Agora);
    }

    internal FaseCronograma FaseComChamadas { get; } = CenarioDosProdutosPrevistos.Fase("HABILITACAO", 2);
    internal FaseCronograma FaseSemChamadas { get; } = CenarioDosProdutosPrevistos.Fase("CLASSIFICACAO", 1);
    internal IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
    internal IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();
    internal IPrazosDaManifestacaoDeInteresseRepository Prazos { get; } = Substitute.For<IPrazosDaManifestacaoDeInteresseRepository>();
    internal TimeProvider Relogio { get; } = Substitute.For<TimeProvider>();
    internal Guid ProcessoId => _publicado.ProcessoId;
    internal IProcessoSeletivoRepository Processos => _publicado.Processos;
    internal ConfiguracaoVigenteDoProcesso Configuracoes => new(_publicado.Processos, _publicado.Codecs);

    internal async Task<Guid> VersaoVigenteAsync() => (await _publicado.VigenteAsync()).VersaoConfiguracaoId;

    /// <summary>Põe na chamada um prazo já registrado, com o início e o fim contados em dias a partir de <see cref="Agora"/>.</summary>
    internal PrazoDaManifestacaoDeInteresse ComPrazo(int chamada, int inicio, int fim)
    {
        NumeroDaChamada numero = NumeroDaChamada.Criar(chamada).Value!;
        PrazoDaManifestacaoDeInteresse prazo = PrazoDaManifestacaoDeInteresse.Definir(ProcessoId, Guid.CreateVersion7(),
            new(numero, PeriodoDaManifestacao.Criar(Agora.AddDays(inicio), Agora.AddDays(fim)).Value!), "outra-conta", Agora.AddDays(-20));
        Prazos.ObterVigenteAsync(ProcessoId, numero, Arg.Any<CancellationToken>()).Returns(prazo);
        return prazo;
    }

    /// <summary>Envia o pedido, com as datas contadas em dias a partir de <see cref="Agora"/>.</summary>
    internal Task<Result> DefinirAsync(int chamada, int? inicio, int? fim, Guid? faseId = null) =>
        DefinirPrazoDaManifestacaoCommandHandler.Handle(
            new(ProcessoId, faseId ?? FaseComChamadas.Id, chamada, Instante(inicio), Instante(fim)),
            Processos, Verificador, _fases, new(Configuracoes, Prazos, UnitOfWork, _fusos, _usuario, Relogio), CancellationToken.None);

    /// <summary>O único prazo que o pedido gravou.</summary>
    internal PrazoDaManifestacaoDeInteresse Gravado() =>
        (PrazoDaManifestacaoDeInteresse)Prazos.ReceivedCalls()
            .Single(static chamada => chamada.GetMethodInfo().Name == nameof(IPrazosDaManifestacaoDeInteresseRepository.Adicionar))
            .GetArguments()[0]!;

    internal async Task NadaFoiGravadoAsync()
    {
        Prazos.DidNotReceiveWithAnyArgs().Adicionar(default!);
        await UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    private static DateTimeOffset? Instante(int? dias) => dias is { } distancia ? Agora.AddDays(distancia) : null;
}
