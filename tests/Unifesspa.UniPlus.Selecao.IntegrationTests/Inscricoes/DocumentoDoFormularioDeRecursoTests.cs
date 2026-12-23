namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;

/// <summary>
/// O edital que declara documento no formulário de recurso não o pede a quem se inscreve. O formulário de recurso é da
/// fase da inscrição, e o processo exige também um documento na inscrição e outro na habilitação, que continuam pedidos.
/// </summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class DocumentoDoFormularioDeRecursoTests(InscricaoDbFixture fixture)
{
    private const string PerguntaDaRenda = "DECLARA_RENDA";
    private const string FormularioDoRecurso = "RECURSO_RESULTADO";
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);

    [Fact(DisplayName = "A tela da inscrição não mostra o documento do recurso nem depende da resposta que só ele usa")]
    public async Task TelaDaInscricao_SemODocumentoDoRecurso()
    {
        Publicado publicado = await PublicarEIniciarAsync(nameof(TelaDaInscricao_SemODocumentoDoRecurso));
        await using UniPlusDbContext db = _cenario.CriarDbContext();

        Result<InscricaoDto> tela = await _cenario.ObterAsync(db, publicado.Processo.Id, Fernanda());
        Result<IReadOnlyList<FormularioApresentadoDoProcessoDto>> formularios =
            await _cenario.ObterFormulariosAsync(db, publicado.Processo.Id, Fernanda());

        ExigenciasDe(tela.Value!.Avaliacao).Should().BeEquivalentTo([publicado.NaInscricao, publicado.NaHabilitacao]);
        formularios.Value!.SelectMany(static f => f.DependenciasDaAvaliacao!.Dados).Should().NotContain(PerguntaDaRenda);
    }

    [Fact(DisplayName = "A avaliação sem gravar não mostra o documento do recurso nem o deixa pendente de resposta")]
    public async Task Previa_SemDocumentoNemPendenciaDoRecurso()
    {
        Publicado publicado = await PublicarEIniciarAsync(nameof(Previa_SemDocumentoNemPendenciaDoRecurso));
        await using UniPlusDbContext db = _cenario.CriarDbContext();

        Result<AvaliacaoDaInscricaoDto> previa = await _cenario.AvaliarAsync(db, publicado.Processo.Id, Fernanda(), respostas: []);

        previa.IsSuccess.Should().BeTrue(previa.Error?.Message);
        ExigenciasDe(previa.Value!).Should().BeEquivalentTo([publicado.NaInscricao, publicado.NaHabilitacao]);
        previa.Value!.Documentos.Fases.SelectMany(static f => f.Pendencias).Should().BeEmpty();
    }

    [Fact(DisplayName = "O envio de arquivo para a exigência do formulário de recurso é recusado, e o da inscrição é aceito")]
    public async Task EnvioDeArquivo_ExigenciaDoRecurso_Recusado()
    {
        Publicado publicado = await PublicarEIniciarAsync(nameof(EnvioDeArquivo_ExigenciaDoRecurso_Recusado));

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> doRecurso = await IniciarEnvioAsync(publicado.Processo.Id, publicado.NoRecurso);
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> daInscricao = await IniciarEnvioAsync(publicado.Processo.Id, publicado.NaInscricao);

        doRecurso.IsFailure.Should().BeTrue("a inscrição não recebe arquivo de recurso");
        doRecurso.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
        daInscricao.IsSuccess.Should().BeTrue(daInscricao.Error?.Message);
    }

    [Fact(DisplayName = "O comprovante do envio não mostra o documento do recurso, ainda que a resposta o tornasse aplicável")]
    public async Task Comprovante_SemODocumentoDoRecurso()
    {
        Publicado publicado = await PublicarEIniciarAsync(nameof(Comprovante_SemODocumentoDoRecurso));
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        Dictionary<string, JsonElement> respostas = new(StringComparer.Ordinal) { [PerguntaDaRenda] = JsonSerializer.SerializeToElement(true) };

        Result<ReciboDaInscricaoDto> envio = await _cenario.EnviarAsync(
            db, publicado.Processo.Id, PedidoDeEnvio(publicado.Processo, respostas), publicado.ETag, "00000916");

        envio.IsSuccess.Should().BeTrue(envio.Error?.Message);
        (_, IReadOnlyList<ComprovanteInscricao> comprovantes) = await _cenario.RelerAsync(publicado.Processo.Id);
        comprovantes.Single().Documentos.Select(static d => d.ExigenciaId).Should().Equal(publicado.NaInscricao);
    }

    private static IUserContext Fernanda() => UsuarioComCpf(PersonasDeTeste.FernandaDrumond);

    private static IEnumerable<Guid> ExigenciasDe(AvaliacaoDaInscricaoDto avaliacao) =>
        avaliacao.Documentos.Fases.SelectMany(static f => f.Documentos).Select(static d => d.ExigenciaId);

    private async Task<Publicado> PublicarEIniciarAsync(string nome)
    {
        (ProcessoSeletivo processo, DocumentoExigido[] documentos) = ProcessoComDocumentoNoRecurso(nome);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (_, InscricaoDto inscricao) = await _cenario.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);

        return new(processo, inscricao.ETag, documentos[0].Id, documentos[1].Id, documentos[2].Id);
    }

    private static (ProcessoSeletivo Processo, DocumentoExigido[] Documentos) ProcessoComDocumentoNoRecurso(string nome)
    {
        DadoColetado renda = DadoColetadoDeTeste.Coletando(PerguntaDaRenda, 1).ComRotulo("Você declara renda?")
            .ComObrigatoriedade(Obrigatoriedade.Sempre).NaSecao(FormularioDeTeste.Secao).Construir();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nome, camposAdicionais: [renda]);
        Guid faseDaInscricao = processo.CronogramaFases.Single().Id;
        FormularioDoRecursoDeTeste.Definir(processo, faseDaInscricao);
        DocumentoExigido[] documentos = Documentos(faseDaInscricao, AcrescentarAHabilitacao(processo));
        processo.DefinirDocumentosExigidos([.. documentos.Select(static (d, ordem) => RegraDeComprovacao.CriarRegraDeDocumento(d, ordem).Value!)])
            .IsSuccess.Should().BeTrue();

        return (processo, documentos);
    }

    private static Guid AcrescentarAHabilitacao(ProcessoSeletivo processo)
    {
        FaseCronograma fase = FaseDaHabilitacao();
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, fase], [], new([])).IsSuccess.Should().BeTrue();
        processo.DefinirFormularioSemConjuntoBasico(FormulariosDoProcessoDeTeste.Habilitacao, fase.Id, obrigatorio: true);

        return fase.Id;
    }

    private static FaseCronograma FaseDaHabilitacao() => FaseCronograma.Criar(ChaveLocal.Criar("fase_habilitacao").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(origemId: Guid.CreateVersion7(), codigo: "HABILITACAO", origemData: OrigemDataFase.NoEdital,
            agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false).ComChamadas(false),
        new DecisoesDeCronogramaDaFase(2, new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 3, 15, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null), bancasRequeridas: []).Value!;

    // Na ordem: o da inscrição, o da habilitação, o geral do recurso e o do recurso que depende da resposta sobre a renda.
    private static DocumentoExigido[] Documentos(Guid faseDaInscricao, Guid faseDaHabilitacao) =>
    [
        Exigencia("COMPROVANTE_RESIDENCIA", faseDaInscricao, FormulariosDoProcessoDeTeste.Inscricao),
        Exigencia("CERTIFICADO_CONCLUSAO", faseDaHabilitacao, FormulariosDoProcessoDeTeste.Habilitacao),
        Exigencia("JUSTIFICATIVA_RECURSO", faseDaInscricao, FormularioDoRecurso),
        Exigencia("COMPROVANTE_RENDA", faseDaInscricao, FormularioDoRecurso, new AplicabilidadeDaExigencia(
            Aplicabilidade.Condicional, [CondicaoGatilho.Criar(0, PerguntaDaRenda, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!])),
    ];

    private static DocumentoExigido Exigencia(string tipo, Guid fase, string formulario, AplicabilidadeDaExigencia? aplicabilidade = null) =>
        DocumentoExigido.Criar(
            ChaveLocal.Criar("exigencia_" + Guid.CreateVersion7().ToString("N")).Value!,
            new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), tipo, $"Documento {tipo}", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal),
                new MomentoDaExigencia(fase, null, FormulariosDoProcessoDeTeste.Codigo(formulario)),
                aplicabilidade ?? new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []),
                new IndeferimentoDoDocumento(false, null, [DocumentoExigidoBaseLegal.Criar("Res. Unifesspa 532/2021, art. 12", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!]),
                RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(true, null).Value!), null)).Value!;

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarEnvioAsync(Guid processoId, Guid exigenciaId)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        IProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(db);

        return await IniciarEnvioDeDocumentoDaInscricaoCommandHandler.Handle(
            new IniciarEnvioDeDocumentoDaInscricaoCommand(processoId, exigenciaId, null, null, "application/pdf", 1024),
            Acesso(db, processos), Inicio(db, processos), Correcoes(db), db, CancellationToken.None);
    }

    private AcessoAoDocumentoDaInscricao Acesso(UniPlusDbContext db, IProcessoSeletivoRepository processos)
    {
        IUserContext usuario = Fernanda();
        ConsultasDaInscricaoDoDono consultas = RepositoriosDaInscricaoDeTeste.Consultas(db, fixture);

        return new(consultas, new DocumentoDaInscricaoRepository(db), usuario,
            new PeriodoDaInscricaoResolver(processos, RegistroCodecs, Fuso()), DentroDoPeriodo, new InscricaoDoDono(consultas, usuario));
    }

    private InicioDoEnvioDeDocumento Inicio(UniPlusDbContext db, IProcessoSeletivoRepository processos)
    {
        IArquivoDoCandidatoStorage armazenamento = Substitute.For<IArquivoDoCandidatoStorage>();
        armazenamento.GerarUrlUploadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns("https://armazenamento.exemplo/envio");

        return new(new VersaoDaInscricaoResolver(processos, RegistroCodecs), new ContextoDaVersaoFixadaResolver(processos, RegistroCodecs),
            _cenario.NovoRepositorioDeInscricao(db), new DocumentoDaInscricaoRepository(db), DentroDoPeriodo, PermissaoParaAlterarArquivos(processos),
            new ArquivoDoPedidoDeEnvio(armazenamento, DentroDoPeriodo, new DocumentoDoArquivoNovo(new DocumentoDaInscricaoRepository(db), Correcoes(db))));
    }

    private CorrecaoPendenteRepository Correcoes(UniPlusDbContext db) => new(db, fixture.Encryption, DentroDoPeriodo);

    private sealed record Publicado(ProcessoSeletivo Processo, string ETag, Guid NaInscricao, Guid NaHabilitacao, Guid NoRecurso);
}
