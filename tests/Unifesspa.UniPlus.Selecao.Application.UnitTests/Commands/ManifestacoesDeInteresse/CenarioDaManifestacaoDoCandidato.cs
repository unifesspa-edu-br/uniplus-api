namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ManifestacoesDeInteresse;

using System.Text.Json;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;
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
/// Uma candidata com inscrição em um processo publicado. A inscrição está presa a uma versão diferente da vigente, e só a
/// versão dela nomeia o curso. O instante do pedido é <see cref="Agora"/>.
/// </summary>
internal sealed class CenarioDaManifestacaoDoCandidato
{
    internal const string Conta = "conta-ficticia";
    internal const string NomeDoProcesso = "PSR 2027";
    internal static readonly DateTimeOffset Agora = CenarioDosProdutosPrevistos.Agora;

    private readonly CenarioDosProdutosPrevistos _publicado = new();
    private readonly IConsultasDaInscricaoDoDono _inscricoes = Substitute.For<IConsultasDaInscricaoDoDono>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly IConvocacaoReader _convocacoes = Substitute.For<IConvocacaoReader>();
    private readonly IResolvedorFusoInstitucional _fusos = Substitute.For<IResolvedorFusoInstitucional>();
    private readonly List<PrazoDaManifestacaoDeInteresse> _prazos = [];
    private readonly List<ManifestacaoDeInteresseRecebida> _confirmadas = [];
    private readonly Guid _versaoDaInscricaoId;
    private Guid _versaoVigenteId;

    internal CenarioDaManifestacaoDoCandidato(ManifestacaoDeInteresse? declaracao = ManifestacaoDeInteresse.UmaVez)
    {
        _publicado.Manifestacao = declaracao;
        PublicarVersaoVigente();
        _convocacoes.DaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        _publicado.Processos.ObterNomeAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(NomeDoProcesso);
        (_versaoDaInscricaoId, OfertaId, NomeDaOferta) = PublicarVersaoDaInscricao();
        Prazos.ListarVigentesAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => _prazos.OrderBy(static prazo => prazo.NumeroDaChamada.Valor).ToList());
        PrepararConsultaDasConfirmacoes();
        _fusos.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.Utc));
        _usuario.Cpf.Returns(PersonasDeTeste.FernandaDrumond.Valor);
        _usuario.UserId.Returns(Conta);
        Relogio.GetUtcNow().Returns(Agora);
        Inscricao = Inscrever(SituacaoInscricao.Enviada);
    }

    internal Guid ProcessoId => _publicado.ProcessoId;
    internal IProcessoSeletivoRepository Processos => _publicado.Processos;
    internal Guid OfertaId { get; }
    internal string NomeDaOferta { get; }
    internal Inscricao Inscricao { get; private set; }
    internal IPrazosDaManifestacaoDeInteresseRepository Prazos { get; } = Substitute.For<IPrazosDaManifestacaoDeInteresseRepository>();
    internal IManifestacoesDeInteresseRepository Confirmacoes { get; } = Substitute.For<IManifestacoesDeInteresseRepository>();
    internal IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();
    internal TimeProvider Relogio { get; } = Substitute.For<TimeProvider>();
    internal ConsultaDaManifestacaoParaChamada ConsultaParaChamada => new(Prazos, Confirmacoes, new(_publicado.Processos, _publicado.Codecs));

    /// <summary>Troca a inscrição ativa da candidata no processo.</summary>
    internal Inscricao Inscrever(SituacaoInscricao situacao, Guid? segundaOpcao = null, Guid? listaDeEspera = null, string conta = Conta)
    {
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(OfertaId, segundaOpcao, listaDeEspera), new Dictionary<string, JsonElement>(),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []);
        Inscricao = Inscricao.Reidratar(Guid.CreateVersion7(), ProcessoId,
            TitularDaInscricao.Reidratar(PersonasDeTeste.FernandaDrumond, conta, "https://issuer"),
            EstadoDaInscricao.Reidratar(situacao, "000001", null),
            FormularioDaInscricao.Reidratar(_versaoDaInscricaoId, preenchimento, new Dictionary<string, JsonElement>(),
                new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio), 1, new DatasDeGravacaoDaInscricao(default, null));
        _inscricoes.ObterDonoDaAtivaPorProcessoECpfAsync(ProcessoId, PersonasDeTeste.FernandaDrumond, Arg.Any<CancellationToken>())
            .Returns(new DonoDaInscricao(Inscricao.Id, conta));
        _inscricoes.ObterPorIdECpfEContaAsync(Inscricao.Id, PersonasDeTeste.FernandaDrumond, conta, Arg.Any<CancellationToken>()).Returns(Inscricao);
        return Inscricao;
    }

    /// <summary>A candidata não tem inscrição ativa: nunca se inscreveu, ou cancelou.</summary>
    internal void SemInscricaoAtiva() =>
        _inscricoes.ObterDonoDaAtivaPorProcessoECpfAsync(default, default!, default).ReturnsForAnyArgs((DonoDaInscricao?)null);

    /// <summary>Põe na chamada um prazo, com o início e o fim contados em dias a partir de <see cref="Agora"/>.</summary>
    internal PrazoDaManifestacaoDeInteresse ComPrazo(int chamada, int inicio, int fim)
    {
        PrazoDaManifestacaoDeInteresse prazo = PrazoDaManifestacaoDeInteresse.Definir(ProcessoId, _versaoVigenteId,
            ChaveLocal.Criar("fase_habilitacao").Value!,
            new(NumeroDaChamada.Criar(chamada).Value!, PeriodoDaManifestacao.Criar(Agora.AddDays(inicio), Agora.AddDays(fim)).Value!),
            "outra-conta", Agora.AddDays(-20));
        Registrar(prazo);
        return prazo;
    }

    /// <summary>Adia o fim do prazo da chamada, que passa a ser o único em vigor nela.</summary>
    internal PrazoDaManifestacaoDeInteresse Adiar(PrazoDaManifestacaoDeInteresse prazo, int fim)
    {
        PrazoDaManifestacaoDeInteresse novo = prazo.Alterar(PeriodoDaManifestacao.Criar(prazo.Inicio, Agora.AddDays(fim)).Value!, "outra-conta", Agora)!;
        _prazos.Remove(prazo);
        Registrar(novo);
        return novo;
    }

    /// <summary>A inscrição já confirmou o interesse na chamada do prazo, no início dele.</summary>
    internal ManifestacaoDeInteresseRecebida JaConfirmada(PrazoDaManifestacaoDeInteresse prazo)
    {
        ManifestacaoDeInteresseRecebida confirmacao = Confirmacao(prazo);
        Confirmacoes.ObterAsync(Inscricao.Id, prazo.NumeroDaChamada, Arg.Any<CancellationToken>()).Returns(confirmacao);
        _confirmadas.Add(confirmacao);
        return confirmacao;
    }

    /// <summary>A inscrição tem uma convocação publicada.</summary>
    internal void Convocada() => _convocacoes.DaInscricaoAsync(Inscricao.Id, Arg.Any<CancellationToken>()).Returns(
    [
        new ConvocacaoView(Guid.CreateVersion7(), Guid.CreateVersion7(), Inscricao.Id, 1, ProcessoId, "fase_habilitacao", Guid.CreateVersion7(),
            new PeriodoDeEnvioView(Agora.AddDays(-9), Agora.AddDays(-5)),
            new GrupoDeVagasDeOrigemView(OfertaId, "AC", "Ampla concorrência")),
    ]);

    /// <summary>
    /// Publica outra versão com a declaração dada. O prazo já registrado conserva a versão anterior; o registrado depois
    /// guarda a nova.
    /// </summary>
    internal void Retificar(ManifestacaoDeInteresse? declaracao)
    {
        _publicado.Manifestacao = declaracao;
        PublicarVersaoVigente();
    }

    internal ManifestacaoDeInteresseRecebida Confirmacao(PrazoDaManifestacaoDeInteresse prazo) =>
        ManifestacaoDeInteresseRecebida.Registrar(prazo, Inscricao.Id, Conta, prazo.Inicio);

    internal Task<Result<ComprovanteDaManifestacaoDto>> ConfirmarAsync(int? chamada = 1) =>
        ManifestarInteresseCommandHandler.Handle(new(ProcessoId, chamada), Leitura,
            new(Leitura, Confirmacoes, Prazos, UnitOfWork, _fusos, _usuario, Relogio), Apresentacao, CancellationToken.None);

    internal Task<Result<ManifestacaoDeInteresseDoCandidatoDto>> ConsultarAsync() =>
        new ObterManifestacaoDoCandidatoQueryHandler(Leitura, Apresentacao, Relogio).Handle(new(ProcessoId), CancellationToken.None);

    internal async Task NadaFoiGravadoAsync()
    {
        Confirmacoes.DidNotReceiveWithAnyArgs().Adicionar(default!);
        await UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    private void Registrar(PrazoDaManifestacaoDeInteresse prazo)
    {
        _prazos.Add(prazo);
        Prazos.ObterVigenteAsync(ProcessoId, prazo.NumeroDaChamada, Arg.Any<CancellationToken>()).Returns(prazo);
    }

    private void PrepararConsultaDasConfirmacoes()
    {
        Confirmacoes.ListarDaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(pedido => _confirmadas.Where(confirmacao => confirmacao.InscricaoId == pedido.ArgAt<Guid>(0)).ToList());
        Confirmacoes.ListarDasInscricoesAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => _confirmadas.Where(confirmacao => confirmacao.ProcessoSeletivoId == pedido.ArgAt<Guid>(0)
                && pedido.ArgAt<IReadOnlyCollection<Guid>>(1).Contains(confirmacao.InscricaoId)).ToList());
    }

    private LeituraDaManifestacaoDoCandidato Leitura =>
        new(new InscricaoDoDono(_inscricoes, _usuario), Prazos, Confirmacoes, new(_publicado.Processos, _publicado.Codecs), _convocacoes);

    private ApresentacaoDaManifestacaoDoCandidato Apresentacao =>
        new(_publicado.Processos, new ContextoDaVersaoFixadaResolver(_publicado.Processos, _publicado.Codecs));

    private void PublicarVersaoVigente()
    {
        _publicado.Cronograma([CenarioDosProdutosPrevistos.Fase("HABILITACAO", 1)]);
        VersaoConfiguracao versao = _publicado.Processos.ObterVersaoVigenteAsync(ProcessoId, Agora, default).Result!;
        _publicado.Processos.ObterVersaoDoProcessoAsync(ProcessoId, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        _versaoVigenteId = versao.Id;
    }

    private (Guid VersaoId, Guid OfertaId, string NomeDaOferta) PublicarVersaoDaInscricao()
    {
        InscricaoAdministrativaDeTeste.Mundo mundo =
            new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond, processoId: ProcessoId).Montar();
        VersaoConfiguracao versao = mundo.Processos.ObterVersoesAsync(ProcessoId, default).Result[0];
        Result<EnvelopeReidratado> lida = mundo.Codecs.Reidratar(versao);
        _publicado.Processos.ObterVersoesPorIdsAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(versao.Id)), Arg.Any<CancellationToken>()).Returns([versao]);
        _publicado.Codecs.LeAVersao(versao.SchemaVersion).Returns(true);
        _publicado.Codecs.Reidratar(versao).Returns(lida);
        OfertaDeCursoCertameDto oferta = ContextoDaVersaoFixadaResolver.OfertasDaVersao(lida.Value!.Configuracao).Single();
        return (versao.Id, oferta.OfertaCursoOrigemId, oferta.Nome);
    }
}
