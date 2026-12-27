namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ManifestacoesDeInteresse;

using NSubstitute;
using NSubstitute.Extensions;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Um processo publicado com duas fases organizadas em chamadas, a habilitação no CEPS e a matrícula no CGA, e uma fase sem
/// chamadas, com os prazos guardados em memória. O instante do pedido é <see cref="Agora"/>.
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
        _publicado.Cronograma([FaseComChamadas, FaseSemChamadas, OutraFaseComChamadas]);
        _fases.DaFaseAsync(ProcessoId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(static chamada => new UnidadeDaFase(chamada.ArgAt<Guid>(1), Guid.NewGuid()));
        Verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        Com(PermissaoSelecao.ManifestacoesDeInteresseConsultar, PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo);
        _fusos.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.Utc));
        _usuario.UserId.Returns(Conta);
        Relogio.GetUtcNow().Returns(Agora);
    }

    internal FaseCronograma FaseComChamadas { get; } = Fase("HABILITACAO", 2, UnidadesDeTeste.Ceps);
    internal FaseCronograma FaseSemChamadas { get; } = Fase("CLASSIFICACAO", 1, UnidadesDeTeste.Ceps);
    internal FaseCronograma OutraFaseComChamadas { get; } = Fase("MATRICULA", 3, UnidadesDeTeste.Cga);
    internal IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
    internal IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();
    internal IPrazosDaManifestacaoDeInteresseRepository Prazos { get; } = Substitute.For<IPrazosDaManifestacaoDeInteresseRepository>();
    internal TimeProvider Relogio { get; } = Substitute.For<TimeProvider>();
    internal Guid ProcessoId => _publicado.ProcessoId;
    internal IProcessoSeletivoRepository Processos => _publicado.Processos;
    internal ConfiguracaoVigenteDoProcesso Configuracoes => new(_publicado.Processos, _publicado.Codecs);

    internal void PublicarDeclaracao(ManifestacaoDeInteresse? declaracao)
    {
        _publicado.Manifestacao = declaracao;
        _publicado.Cronograma([FaseComChamadas, FaseSemChamadas, OutraFaseComChamadas]);
    }

    internal void PublicarTrocaDaUnidade()
    {
        FaseComChamadas.AtualizarDe(Fase("HABILITACAO", 2, UnidadesDeTeste.Cga), []);
        _publicado.Cronograma([FaseComChamadas, FaseSemChamadas, OutraFaseComChamadas]);
    }

    /// <summary>Deixa a pessoa só com as permissões dadas, na decisão que a consulta do prazo toma.</summary>
    internal void Com(params PermissaoSelecao[] concedidas) => Decidindo(new("betina.neves", concedidas));

    internal void Decidindo(DecisoesDeAcessoDeTeste pessoa) =>
        Verificador.Configure().AvaliarAsync(default!, default, default).ReturnsForAnyArgs(
            chamada => Task.FromResult(pessoa.Decidir(chamada.ArgAt<PermissionRequirement>(0), chamada.ArgAt<ResourceContext?>(1)!)));

    internal async Task<Guid> VersaoVigenteAsync() => (await _publicado.VigenteAsync()).VersaoConfiguracaoId;

    /// <summary>
    /// Põe na chamada um prazo já registrado na fase informada (por padrão, a habilitação), com o início e o fim contados em
    /// dias a partir de <see cref="Agora"/>.
    /// </summary>
    internal PrazoDaManifestacaoDeInteresse ComPrazo(int chamada, int inicio, int fim, FaseCronograma? fase = null)
    {
        NumeroDaChamada numero = NumeroDaChamada.Criar(chamada).Value!;
        PrazoDaManifestacaoDeInteresse prazo = PrazoDaManifestacaoDeInteresse.Definir(ProcessoId, Guid.CreateVersion7(),
            (fase ?? FaseComChamadas).Chave, new(numero, PeriodoDaManifestacao.Criar(Agora.AddDays(inicio), Agora.AddDays(fim)).Value!), "outra-conta", Agora.AddDays(-20));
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

    // A matrícula recebe a marca de chamadas aqui; a habilitação já a tem.
    private static FaseCronograma Fase(string codigo, int ordem, UnidadeResponsavelSnapshot unidade)
    {
        OrigemDoTipoDeFase origem = OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), codigo, OrigemDataFase.NoEdital,
            agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false);
        return FaseCronograma.Criar(ChaveLocal.Criar(codigo.ToLowerInvariant()).Value!,
            origem.ComChamadas(codigo == "MATRICULA" ? true : null),
            new DecisoesDeCronogramaDaFase(ordem, Inicio: Agora, Fim: Agora.AddDays(10), UnidadeResponsavel: unidade),
            new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
            bancasRequeridas: []).Value!;
    }

    private static DateTimeOffset? Instante(int? dias) => dias is { } distancia ? Agora.AddDays(distancia) : null;
}
