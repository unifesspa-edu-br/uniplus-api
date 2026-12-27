namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O recurso contra o resultado preliminar da classificação, com o edital do PSR publicado em produção: dois dias úteis, todos os
/// participantes podem recorrer e o formulário pede a justificativa e um termo. A versão publicada tem a homologação das inscrições;
/// sem pedir o contrário, o cenário usa o edital já sem ela e com os documentos de <see cref="DocumentosNoRecursoDoPsr"/>.
/// </summary>
internal sealed class CenarioDoRecurso
{
    internal const string Psr = "psr";
    internal const string Medicina = "medicina";
    internal const string Formulario = RecursoContraAClassificacaoDoPsr.Formulario;
    internal const string Justificativa = RecursoContraAClassificacaoDoPsr.Justificativa;
    internal const string Texto = RecursoContraAClassificacaoDoPsr.Texto;
    internal static readonly DateTimeOffset PublicadoEm = RecursoContraAClassificacaoDoPsr.PublicadoEm;
    internal static readonly DateTimeOffset Fim = RecursoContraAClassificacaoDoPsr.Fim;

    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly IConsultasDaInscricaoDoDono _inscricoes = Substitute.For<IConsultasDaInscricaoDoDono>();
    private readonly IPrazoDeRecursoRepository _prazos = Substitute.For<IPrazoDeRecursoRepository>();
    private readonly IAtoDoProcessoRepository _atos = Substitute.For<IAtoDoProcessoRepository>();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IComprovanteDaInscricaoRepository _comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();
    private readonly IResolvedorFusoInstitucional _fuso = Substitute.For<IResolvedorFusoInstitucional>();
    private readonly IRegistroCodecsEnvelope _edital;
    private readonly HabilitacaoDoRecurso? _habilitacao;
    private readonly LeituraDosResultadosRecorriveis _resultados;
    private readonly DireitoDaPessoaDeRecorrer _direito;

    public CenarioDoRecurso(
        bool enviada = true, bool comHomologacao = false, string edital = Psr, Func<ColetaDeclarada, ColetaDeclarada>? ajustarAColeta = null,
        HabilitacaoDoRecurso? habilitacao = null)
    {
        _habilitacao = habilitacao;
        _edital = EditalDoCenario(habilitacao, comHomologacao, ajustarAColeta);
        Inscricao = enviada
            ? ApoioDaListaDeInscricoes.Enviada(PersonasDeTeste.FernandaDrumond, ProcessoId)
            : ApoioDaListaDeInscricoes.Rascunho(PersonasDeTeste.FernandaDrumond, ProcessoId);
        VersaoConfiguracao versao = EditalPublicado(edital);
        AtoDoProcesso ato = habilitacao?.Ato(versao) ?? RecursoContraAClassificacaoDoPsr.ResultadoPreliminar(versao, Guid.CreateVersion7());
        Prazo = RecursoContraAClassificacaoDoPsr.Prazo(ato, versao);
        Preparar(versao, ato);
        _resultados = new(_prazos, _atos, _processos, _edital);
        _direito = new(habilitacao?.Provedores(Inscricao) ?? [new DecisoesDaPessoaNaClassificacao(Calculo, _atos)]);
        DocumentosAReenviar = DocumentosDasBancas(versao);
        AvisoAntesDePublicar = habilitacao is null ? AvisoDoPreliminar(versao) : null;
        Consulta = new(new InscricaoDoDono(_inscricoes, _usuario), Trava, _resultados, Recursos);
    }

    internal static Guid ProcessoId { get; } = Guid.CreateVersion7();

    internal DocumentosAReenviarDaPessoa DocumentosAReenviar { get; }

    internal FakeTimeProvider Relogio { get; } = new(PublicadoEm.AddHours(1));

    internal Inscricao Inscricao { get; }

    internal PrazoDeRecurso Prazo { get; }

    /// <summary>O aviso que a consulta dos itens a publicar mostraria antes de o resultado sair.</summary>
    internal string? AvisoAntesDePublicar { get; }

    internal RecursosEmMemoria Recursos { get; } = new();

    internal DocumentosDoRecursoEmMemoria Documentos { get; } = new();

    internal ITravaDaInscricao Trava { get; } = Substitute.For<ITravaDaInscricao>();

    internal IProcessoSeletivoRepository Processos => _processos;

    internal IPrazoDeRecursoRepository Prazos => _prazos;

    internal LeituraDosResultadosRecorriveis Resultados => _resultados;

    internal IComprovanteDaInscricaoRepository ComprovantesDaInscricao => _comprovantes;

    internal IUserContext Usuario => _usuario;

    internal DireitoDaPessoaDeRecorrer Direito => _direito;

    internal IResultadoDaPessoaNaClassificacao Calculo { get; } = Substitute.For<IResultadoDaPessoaNaClassificacao>();

    internal async Task<ResultadoRecorrivel> ResultadoAsync() => (await _resultados.ObterAsync(ProcessoId, Prazo.Id, CancellationToken.None)).Value!;

    internal IUnitOfWork UnidadeDeTrabalho { get; } = Substitute.For<IUnitOfWork>();

    internal ConsultaDoRecursoApresentado Consulta { get; }

    internal static DecisaoContestadaDto Classificacao => RecursoContraAClassificacaoDoPsr.Classificacao;

    /// <summary>O que o último envio publicou para depois da gravação.</summary>
    internal IReadOnlyList<object> EventosDoUltimoEnvio { get; private set; } = [];

    internal async Task<Result<RecursoRecebidoDto>> Apresentar(RecursoRequest request, Guid? prazoId = null) => Guardar(
        await ApresentarRecursoCommandHandler.Handle(
            new(ProcessoId, prazoId ?? Prazo.Id, request), _processos, Conferencia(), Recebimento(), UnidadeDeTrabalho, CancellationToken.None));

    internal async Task<Result<RecursoRecebidoDto>> Alterar(RecursoRequest request, string? etag) => Guardar(
        await AlterarRecursoCommandHandler.Handle(
            new(ProcessoId, Prazo.Id, request, etag is null ? PrecondicaoIfMatch.Ausente : PrecondicaoIfMatch.DeTags([etag])),
            _processos, Conferencia(), Recebimento(), UnidadeDeTrabalho, CancellationToken.None));

    internal async Task<IReadOnlyList<RecursoDaInscricaoDto>> Listar() =>
        (await new ListaDosRecursosDaInscricao(_resultados, Recursos, _direito, Relogio).ListarAsync(Inscricao, CancellationToken.None)).Value!;

    internal Task<Result<FormularioDoRecursoDto>> ObterFormulario() =>
        new FormularioParaRecorrer(_resultados, _direito, _edital, Recursos, Documentos, NaoAceitos(), Relogio)
            .ObterAsync(Inscricao, Prazo.Id, CancellationToken.None);

    internal Task<Result<ComprovanteDoRecursoDto>> ObterComprovante(int versao) => ObterComprovanteDoRecursoQueryHandler.Handle(
        new(ProcessoId, Prazo.Id, versao), Consulta,
        new MontagemDoComprovanteDoRecurso(_comprovantes, _processos, Documentos, DocumentosAReenviar, Integrantes(), Relogio), CancellationToken.None);

    internal async Task<RecursoDto> ObterRecurso() => (await ObterRecursoQueryHandler.Handle(
        new(ProcessoId, Prazo.Id), Consulta, Documentos,
        new DecisoesPublicadasDoRecurso(Substitute.For<IJulgamentosDoDefinitivoRepository>(),
            new ConfiguracaoVigenteDoProcesso(_processos, _edital), Substitute.For<IMotivoDeDecisaoDoProcessoRepository>(),
            Substitute.For<ICifradorDeTextoSensivel>()), Relogio, CancellationToken.None)).Value!;

    private static IRegistroCodecsEnvelope EditalDoCenario(
        HabilitacaoDoRecurso? habilitacao, bool comHomologacao, Func<ColetaDeclarada, ColetaDeclarada>? ajustarAColeta)
    {
        if (habilitacao is not null)
        {
            return habilitacao;
        }

        return comHomologacao ? new EnvelopeCodec() : new EditalSemHomologacao(ajustarAColeta, DocumentosNoRecursoDoPsr.Acrescentar);
    }

    private DocumentosAReenviarDaPessoa DocumentosDasBancas(VersaoConfiguracao versao)
    {
        VersaoConfiguracao daChamada = _habilitacao?.VersaoDaChamada ?? versao;
        _processos.ObterVersaoDoProcessoAsync(ProcessoId, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        _processos.ObterVersaoDoProcessoAsync(ProcessoId, daChamada.Id, Arg.Any<CancellationToken>()).Returns(daChamada);

        Documentos.Pessoas.UnionWith(_habilitacao is null ? [] : HabilitacaoDoRecurso.Familia);

        return new(_habilitacao?.Leitura ?? LeituraSemBancas(), new ConfiguracaoVigenteDoProcesso(_processos, _edital),
            _habilitacao?.ItensDoParecer ?? Substitute.For<IItensDoParecerPublicado>(), Documentos);
    }

    private string? AvisoDoPreliminar(VersaoConfiguracao versao)
    {
        ConfiguracaoPublicada configuracao = _edital.Reidratar(versao).Value!.Configuracao;

        return new RecursoContraOsItensPrevistos(_prazos, new ConfiguracaoVigenteDoProcesso(_processos, _edital), _direito, Substitute.For<IJulgamentosDeRecurso>())
            .AvisoAntesDePublicar(configuracao, RecursoContraAClassificacaoDoPsr.ItemDoPreliminar(configuracao));
    }

    private DocumentosNaoAceitosNoFormulario NaoAceitos() => new(
        DocumentosAReenviar, _habilitacao?.Motivos ?? Substitute.For<IMotivoDeDecisaoDoProcessoRepository>(), Integrantes());

    internal IntegrantesDaFamiliaNaChamada Integrantes() => new(
        _habilitacao?.Convocacoes ?? Substitute.For<IConvocacaoReader>(), _habilitacao?.Envios ?? Substitute.For<ILeitorDosEnviosDasInscricoes>(),
        _habilitacao?.Comprovantes ?? _comprovantes);

    private static LeituraDaPessoaNasBancas LeituraSemBancas() => new(
        Substitute.For<IEncaminhamentosDaConvocacaoRepository>(), Substitute.For<IResultadosDasAvaliacoesRepository>(),
        Substitute.For<IAvaliacoesDaConvocacaoRepository>(), Substitute.For<ICifradorDoParecer>(), Substitute.For<IConvocacaoReader>());

    internal static RecursoRequest Pedido(string? texto = Texto, bool aceita = true, params DecisaoContestadaDto[] decisoes) =>
        RecursoContraAClassificacaoDoPsr.Pedido(texto, aceita, decisoes);

    private Result<RecursoRecebidoDto> Guardar((Result<RecursoRecebidoDto> Resposta, IEnumerable<object> Eventos) envio)
    {
        EventosDoUltimoEnvio = [.. envio.Eventos];
        return envio.Resposta;
    }

    private ConferenciaDoRecurso Conferencia() => new(
        Consulta, new RelogioDoEnvio(Relogio, _fuso), _direito, Documentos,
        new ConferenciaDosDocumentosNaoAceitos(DocumentosAReenviar, Integrantes()));

    private RecebimentoDoRecurso Recebimento() => new(
        Conferencia(), Recursos, Documentos, _comprovantes, new RegistroDosDocumentosReenviados(DocumentosAReenviar, Recursos));

    /// <summary>Os bytes do edital como publicados em produção.</summary>
    internal static byte[] BytesDoEdital(string edital) =>
        File.ReadAllBytes(Path.Join(AppContext.BaseDirectory, "historicos-prd", $"{edital}-publicado-em-producao.envelope.json"));

    private static VersaoConfiguracao EditalPublicado(string edital) => RecursoContraAClassificacaoDoPsr.Edital(ProcessoId, BytesDoEdital(edital));

    private void Preparar(VersaoConfiguracao versao, AtoDoProcesso ato)
    {
        _usuario.Cpf.Returns(PersonasDeTeste.FernandaDrumond.Valor);
        _usuario.UserId.Returns(Inscricao.Titular.ContaId);
        _fuso.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.FindSystemTimeZoneById("America/Belem")));
        _inscricoes.ObterDonoDaAtivaPorProcessoECpfAsync(ProcessoId, Arg.Any<Cpf>(), Arg.Any<CancellationToken>())
            .Returns(new DonoDaInscricao(Inscricao.Id, Inscricao.Titular.ContaId));
        _inscricoes.ObterPorIdECpfEContaAsync(Inscricao.Id, Arg.Any<Cpf>(), Inscricao.Titular.ContaId, Arg.Any<CancellationToken>()).Returns(Inscricao);
        _prazos.ObterDoProcessoAsync(ProcessoId, Prazo.Id, Arg.Any<CancellationToken>()).Returns(Prazo);
        _prazos.ListarDoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns([Prazo]);
        _atos.ListarDoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns([ato]);
        _processos.ObterVersoesPorIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([versao]);
        _processos.ObterNomeAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns("PSR 2027");
        ComprovanteInscricao comprovante = ComprovanteDeTeste.Emitir(Inscricao, ComprovanteDeTeste.Respostas(("NOME", PersonasDeTeste.NomeFernandaDrumond)));
        _comprovantes.ObterIdDoMaisRecenteAsync(Inscricao.Id, Arg.Any<CancellationToken>()).Returns(comprovante.Id);
        _comprovantes.ObterPorIdAsync(Inscricao.Id, comprovante.Id, Arg.Any<CancellationToken>()).Returns(comprovante);
    }
}
