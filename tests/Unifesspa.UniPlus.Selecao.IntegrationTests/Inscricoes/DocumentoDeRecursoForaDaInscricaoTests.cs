namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDoDocumentoDeRecurso;

/// <summary>Documento de recurso não faz parte da inscrição (UNI-REQ-0271).</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class DocumentoDeRecursoForaDaInscricaoTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);

    private static DateTimeOffset Agora => CenarioDeInscricaoPublicada.DentroDoPeriodo.GetUtcNow();

    [Fact(DisplayName = "O preenchimento do recurso não está entre os preenchimentos da inscrição")]
    public async Task ListarFormularios_SemOPreenchimentoDoRecurso()
    {
        Gravado gravado = await GravarAsync(nameof(ListarFormularios_SemOPreenchimentoDoRecurso));
        await using UniPlusDbContext db = _cenario.CriarDbContext();

        IReadOnlyDictionary<Guid, string> formularios = await new DocumentoDaInscricaoRepository(db)
            .ListarFormulariosDosPreenchimentosAsync(gravado.InscricaoId);

        formularios.Keys.Should().Equal(gravado.Preenchimento.Id);
    }

    [Fact(DisplayName = "O documento de recurso não está entre os documentos da inscrição")]
    public async Task ListarApresentacoes_SemODocumentoDoRecurso()
    {
        Gravado gravado = await GravarAsync(nameof(ListarApresentacoes_SemODocumentoDoRecurso));
        await using UniPlusDbContext db = _cenario.CriarDbContext();

        IReadOnlyList<ApresentacaoDeDocumento> documentos = await new DocumentoDaInscricaoRepository(db)
            .ListarApresentacoesDaInscricaoAsync(gravado.InscricaoId);

        documentos.Select(static d => d.Id).Should().Equal(gravado.DaInscricao.Documento.Id);
    }

    [Fact(DisplayName = "O arquivo de recurso, ligado ou retirado, não está entre os arquivos da inscrição")]
    public async Task ListarArquivos_SemOsArquivosDoRecurso()
    {
        Gravado gravado = await GravarAsync(nameof(ListarArquivos_SemOsArquivosDoRecurso));
        await using UniPlusDbContext db = _cenario.CriarDbContext();

        IReadOnlyList<ArquivoDaApresentacao> arquivos = await new DocumentoDaInscricaoRepository(db)
            .ListarArquivosDaInscricaoAsync(gravado.InscricaoId);

        arquivos.Select(static a => a.Id).Should().Equal(gravado.DaInscricao.Arquivo.Id);
    }

    [Fact(DisplayName = "A limpeza do descarte alcança também o arquivo de recurso")]
    public async Task ListarArquivosParaLimpeza_ComOsArquivosDoRecurso()
    {
        Gravado gravado = await GravarAsync(nameof(ListarArquivosParaLimpeza_ComOsArquivosDoRecurso));
        await using UniPlusDbContext db = _cenario.CriarDbContext();

        IReadOnlyList<ArquivoDaApresentacao> arquivos = await new DocumentoDaInscricaoRepository(db)
            .ListarArquivosParaLimpezaAsync(gravado.InscricaoId);

        arquivos.Select(static a => a.Id).Should().BeEquivalentTo(
            [gravado.DaInscricao.Arquivo.Id, gravado.DoRecurso.Arquivo.Id, gravado.RetiradoDoRecurso.Id]);
    }

    [Fact(DisplayName = "A confirmação e a remoção pela inscrição não encontram o arquivo de recurso")]
    public async Task ResolverArquivoDaInscricao_ArquivoDoRecurso_NaoEncontrado()
    {
        Gravado gravado = await GravarAsync(nameof(ResolverArquivoDaInscricao_ArquivoDoRecurso_NaoEncontrado));
        (Inscricao inscricao, _) = await _cenario.RelerAsync(gravado.ProcessoId);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        AcessoAoDocumentoDaInscricao acesso = Acesso(db);

        await ConferirSoODaInscricaoAsync(gravado, id => acesso.ResolverArquivoAsync(id, inscricao, CancellationToken.None));
    }

    [Fact(DisplayName = "A abertura pelo dono não encontra o arquivo de recurso")]
    public async Task ResolverArquivoDoDono_ArquivoDoRecurso_NaoEncontrado()
    {
        Gravado gravado = await GravarAsync(nameof(ResolverArquivoDoDono_ArquivoDoRecurso_NaoEncontrado));
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        AcessoAoDocumentoDaInscricao acesso = Acesso(db);

        await ConferirSoODaInscricaoAsync(gravado, id => acesso.ResolverArquivoDoDonoAsync(gravado.ProcessoId, id, CancellationToken.None));
    }

    [Fact(DisplayName = "A correção aplicada no envio não retira arquivo de recurso")]
    public async Task AplicarCorrecao_NaoRetiraArquivoDoRecurso()
    {
        Gravado gravado = await GravarAsync(nameof(AplicarCorrecao_NaoRetiraArquivoDoRecurso));
        (Inscricao inscricao, _) = await _cenario.RelerAsync(gravado.ProcessoId);

        await AplicarRetiradaAsync(gravado, inscricao, [gravado.DaInscricao.Arquivo.Id, gravado.DoRecurso.Arquivo.Id]);

        await ConferirBancoAsync(gravado, [gravado.DoRecurso.Documento.Id], [gravado.DoRecurso.Arquivo.Id, gravado.RetiradoDoRecurso.Id]);
    }

    [Theory(DisplayName = "O histórico do envio da inscrição não registra documento de recurso já carregado no mesmo contexto")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RegistrarHistorico_ComODocumentoDoRecursoRastreado_NaoORegistra(bool comODocumento)
    {
        Gravado gravado = await GravarAsync(nameof(RegistrarHistorico_ComODocumentoDoRecursoRastreado_NaoORegistra) + comODocumento);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        await RastrearODoRecursoAsync(db, gravado, comODocumento);

        await RegistrarHistoricoAsync(db, gravado);

        List<Guid> registrados = await db.Set<HistoricoDoDocumento>().Where(h => h.InscricaoId == gravado.InscricaoId)
            .Select(static h => h.ArquivoId).ToListAsync();
        registrados.Should().Equal(gravado.DaInscricao.Arquivo.Id);
    }

    private static async Task RastrearODoRecursoAsync(UniPlusDbContext db, Gravado gravado, bool comODocumento)
    {
        await db.ArquivosDaApresentacao.Where(a => a.Id == gravado.DoRecurso.Arquivo.Id || a.Id == gravado.RetiradoDoRecurso.Id).LoadAsync();
        if (comODocumento)
        {
            await db.ApresentacoesDeDocumento.Where(d => d.Id == gravado.DoRecurso.Documento.Id).LoadAsync();
        }
    }

    private static async Task RegistrarHistoricoAsync(UniPlusDbContext db, Gravado gravado)
    {
        await new HistoricoDosDocumentosNoEnvio(db, new HistoricoDaInscricaoRepository(db)).RegistrarAsync(
            new AutoriaDoEnvio(gravado.InscricaoId, "conta-fernanda-drumond", Agora),
            [NoComprovante(gravado.DaInscricao.Documento, HashDaInscricao), NoComprovante(gravado.DoRecurso.Documento, HashDoRecurso)],
            CancellationToken.None);
        await db.SaveChangesAsync();
    }

    private Task<Gravado> GravarAsync(string nome) => new CenarioDoDocumentoDeRecurso(_cenario).GravarAsync(nome);

    private static async Task ConferirSoODaInscricaoAsync(Gravado gravado, Func<Guid, Task<Result<ArquivoDaApresentacao>>> resolver)
    {
        (await resolver(gravado.DaInscricao.Arquivo.Id)).IsSuccess.Should().BeTrue();
        (await resolver(gravado.DoRecurso.Arquivo.Id)).Error.Should().Be(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
        (await resolver(gravado.RetiradoDoRecurso.Id)).Error.Should().Be(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
    }

    private AcessoAoDocumentoDaInscricao Acesso(UniPlusDbContext db)
    {
        IUserContext usuario = CenarioDeInscricaoPublicada.UsuarioComCpf(PersonasDeTeste.FernandaDrumond);
        ConsultasDaInscricaoDoDono consultas = RepositoriosDaInscricaoDeTeste.Consultas(db, fixture);
        PeriodoDaInscricaoResolver periodo = new(ProcessoSeletivoRepositoryDeTeste.Criar(db), CenarioDeInscricaoPublicada.RegistroCodecs, CenarioDeInscricaoPublicada.Fuso());

        return new(consultas, new DocumentoDaInscricaoRepository(db), usuario, periodo,
            CenarioDeInscricaoPublicada.DentroDoPeriodo, new InscricaoDoDono(consultas, usuario));
    }

    private async Task AplicarRetiradaAsync(Gravado gravado, Inscricao inscricao, IReadOnlyList<Guid> arquivos)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        AplicacaoDaCorrecaoNoEnvio aplicacao = new(db, new DocumentoDaInscricaoRepository(db), new ArquivosAApagarRepository(db), Substitute.For<ICorrecaoPendenteRepository>());
        ContextoDaVersaoFixadaResolver versoes = new(ProcessoSeletivoRepositoryDeTeste.Criar(db), CenarioDeInscricaoPublicada.RegistroCodecs);
        ContextoDaVersaoFixada versao = (await versoes.ResolverAsync(
            inscricao.Formulario.VersaoFormularioId, inscricao.ProcessoSeletivoId, null, null, CancellationToken.None)).Value!;

        await aplicacao.AplicarAsync(gravado.InscricaoId, RetiradaPendente(gravado, inscricao, arquivos), new HashSet<Guid>(),
            versao.Configuracao, Agora, CancellationToken.None);
        await db.SaveChangesAsync();
    }

    private static CorrecoesDaInscricao RetiradaPendente(Gravado gravado, Inscricao inscricao, IReadOnlyList<Guid> arquivos)
    {
        CorrecaoPendente correcao = CorrecaoPendente.Criar(gravado.InscricaoId, gravado.Preenchimento.Id, inscricao.Formulario);
        foreach (Guid arquivo in arquivos) correcao.MarcarRetirada(arquivo);
        Dictionary<string, Guid> preenchimentos = new(StringComparer.Ordinal) { [gravado.Preenchimento.FormularioCodigo!] = gravado.Preenchimento.Id };

        return new(gravado.InscricaoId, preenchimentos, [correcao]);
    }

    private async Task ConferirBancoAsync(Gravado gravado, Guid[] documentos, Guid[] arquivos)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (await db.ApresentacoesDeDocumento.Where(d => d.InscricaoId == gravado.InscricaoId).Select(static d => d.Id).ToListAsync())
            .Should().BeEquivalentTo(documentos);
        (await db.ArquivosDaApresentacao.Where(a => a.InscricaoId == gravado.InscricaoId).Select(static a => a.Id).ToListAsync())
            .Should().BeEquivalentTo(arquivos);
    }

    private static DocumentoDoComprovante NoComprovante(ApresentacaoDeDocumento documento, string hash) => new(
        documento.ExigenciaId, documento.TipoDocumentoCodigo, documento.NomeDoDocumento, Obrigatorio: false, "APRESENTADO",
        documento.MembroId, ConsequenciaDoDescumprimento: null, [new ArquivoDoComprovante(hash, 1024, "PDF")]);
}
