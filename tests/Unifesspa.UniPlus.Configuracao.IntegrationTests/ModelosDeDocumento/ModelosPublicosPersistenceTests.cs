namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

[Collection(ConfiguracaoDbCollection.Name)]
public sealed class ModelosPublicosPersistenceTests(ConfiguracaoDbFixture fixture)
{
    private static readonly TimeProvider Clock = new RelogioFixo(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Listar_ArquivosCopiados_DevolveSomenteAtivosECopiados()
    {
        await using UniPlusDbContext context = fixture.CreateDbContext("persona-modelo");
        ModeloDeDocumento modelo = Criar(context);
        ArquivoDoModeloDeDocumento pdf = Confirmar(modelo, "PDF");
        ArquivoDoModeloDeDocumento docx = Confirmar(modelo, "DOCX");
        modelo.Ativar(Clock);
        await context.SaveChangesAsync();
        ModeloDeDocumentoRepository repositorio = new(context);
        await repositorio.MarcarCopiadoAoAcervoAsync(pdf.Id, Clock.GetUtcNow(), default);
        await ConferirArquivosAsync(repositorio, modelo, "PDF");
        await repositorio.MarcarCopiadoAoAcervoAsync(docx.Id, Clock.GetUtcNow(), default);
        await ConferirArquivosAsync(repositorio, modelo, "PDF", "DOCX");
        modelo.Inativar();
        await context.SaveChangesAsync();
        (await repositorio.ListarAtivosComArquivoCopiadoAsync(default)).Should().NotContain(m => m.Id == modelo.Id);
    }

    [Fact]
    public async Task ListarAtivosComArquivoNoAcervoAsync_ArquivosCopiados_MapeiaDadosEOrdenaPorFormato()
    {
        await using UniPlusDbContext context = fixture.CreateDbContext("persona-leitor-modelo");
        ModeloDeDocumento modelo = Criar(context);
        ArquivoDoModeloDeDocumento docx = Confirmar(modelo, "DOCX");
        ArquivoDoModeloDeDocumento pdf = Confirmar(modelo, "PDF");
        ArquivoDoModeloDeDocumento pendente = Confirmar(modelo, "XLSX");
        modelo.Ativar(Clock);
        await context.SaveChangesAsync();
        ModeloDeDocumentoRepository repositorio = new(context);
        await repositorio.MarcarCopiadoAoAcervoAsync(pdf.Id, Clock.GetUtcNow(), default);
        await repositorio.MarcarCopiadoAoAcervoAsync(docx.Id, Clock.GetUtcNow(), default);
        await ConferirLeitorAsync(repositorio, modelo, pdf, docx, pendente);
    }

    private static async Task ConferirLeitorAsync(ModeloDeDocumentoRepository repositorio, ModeloDeDocumento modelo,
        ArquivoDoModeloDeDocumento pdf, ArquivoDoModeloDeDocumento docx, ArquivoDoModeloDeDocumento pendente)
    {
        ModeloDeDocumentoAtivoReader leitor = new(repositorio);
        ModeloDeDocumentoAtivoView view = (await leitor.ListarAtivosComArquivoNoAcervoAsync(default)).Single(m => m.Id == modelo.Id);
        view.TipoDocumentoId.Should().Be(modelo.TipoDeDocumentoId);
        view.Nome.Should().Be(modelo.Nome);
        view.Arquivos.Should().Equal(new ArquivoDoModeloNoAcervoView(pdf.Formato, 42, new string('a', 64), pdf.ChaveNoAcervoPublico),
            new ArquivoDoModeloNoAcervoView(docx.Formato, 42, new string('a', 64), docx.ChaveNoAcervoPublico));
        view.Arquivos.Should().NotContain(a => a.ChaveNoAcervoPublico == pendente.ChaveNoAcervoPublico);
    }

    [Fact]
    public async Task ExisteCopiaPendente_ConsideraSomenteConfirmadosDeModelosAtivos()
    {
        await using UniPlusDbContext context = fixture.CreateDbContext("persona-pendencia");
        await using IDbContextTransaction transacao = await context.Database.BeginTransactionAsync();
        await context.ModelosDeDocumentoDoCadastro.ExecuteUpdateAsync(s => s.SetProperty(m => m.Situacao, SituacaoDoModeloDeDocumento.Inativo));
        ModeloDeDocumento modelo = Criar(context);
        ArquivoDoModeloDeDocumento pdf = Confirmar(modelo, "PDF");
        modelo.Ativar(Clock);
        await context.SaveChangesAsync();
        ModeloDeDocumentoRepository repositorio = new(context);

        await ConferirPendenciaAsync(repositorio, modelo, true);
        await repositorio.MarcarCopiadoAoAcervoAsync(pdf.Id, Clock.GetUtcNow(), default);
        await ConferirPendenciaAsync(repositorio, modelo, false);

        await ConferirArquivosNaoPublicaveisAsync(context, repositorio, modelo);
    }

    private static async Task ConferirArquivosNaoPublicaveisAsync(UniPlusDbContext context, ModeloDeDocumentoRepository repositorio, ModeloDeDocumento modelo)
    {
        ArquivoDoModeloDeDocumento docx = Confirmar(modelo, "DOCX");
        await context.SaveChangesAsync();
        (await repositorio.ExisteCopiaPendenteAsync(default)).Should().BeTrue();
        await ConferirSolicitacaoAsync(repositorio, modelo, docx);
        modelo.Inativar();
        await context.SaveChangesAsync();
        await ConferirPendenciaAsync(repositorio, modelo, false);
        modelo.Ativar(Clock);
        modelo.Retirar(docx, Clock);
        modelo.IniciarEnvio("XLSX", "modelo", Clock, TimeSpan.Zero);
        await context.SaveChangesAsync();
        await ConferirPendenciaAsync(repositorio, modelo, false);
    }

    private static async Task ConferirSolicitacaoAsync(ModeloDeDocumentoRepository repositorio, ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento esperado)
    {
        ModeloDeDocumento carregado = (await repositorio.ListarAtivosComCopiaPendenteAsync(default)).Single(m => m.Id == modelo.Id);
        carregado.SolicitarCopiaDosArquivosPendentes(Clock);
        carregado.DomainEvents.Cast<Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos.CopiaDoArquivoDoModeloSolicitadaEvent>()
            .Select(e => e.ArquivoId).Should().Equal(esperado.Id);
    }

    private static async Task ConferirPendenciaAsync(ModeloDeDocumentoRepository repositorio, ModeloDeDocumento modelo, bool esperada)
    {
        (await repositorio.ExisteCopiaPendenteAsync(default)).Should().Be(esperada);
        IReadOnlyList<ModeloDeDocumento> lista = await repositorio.ListarAtivosComCopiaPendenteAsync(default);
        if (esperada) lista.Should().ContainSingle(m => m.Id == modelo.Id).Which.Arquivos.Should().NotBeEmpty();
        else lista.Should().NotContain(m => m.Id == modelo.Id);
    }

    [Fact]
    public async Task Remover_PendenteVencido_MantemArquivoConfirmado()
    {
        await using UniPlusDbContext context = fixture.CreateDbContext("persona-limpeza");
        ModeloDeDocumento modelo = Criar(context);
        ArquivoDoModeloDeDocumento pendente = modelo.IniciarEnvio("PDF", "modelo", Clock, TimeSpan.Zero).Value!;
        ArquivoDoModeloDeDocumento confirmado = Confirmar(modelo, "DOCX");
        await context.SaveChangesAsync();
        TimeProvider depois = new RelogioFixo(Clock.GetUtcNow().AddHours(2));
        RemocaoDeEnviosPendentesVencidos rotina = new(depois, NullLogger<RemocaoDeEnviosPendentesVencidos>.Instance);
        await rotina.RemoverAsync([new(new ModeloDeDocumentoRepository(context))], default);
        context.ChangeTracker.Clear();
        (await context.Set<ArquivoDoModeloDeDocumento>().AnyAsync(a => a.Id == pendente.Id)).Should().BeFalse();
        (await context.Set<ArquivoDoModeloDeDocumento>().AnyAsync(a => a.Id == confirmado.Id)).Should().BeTrue();
    }

    private static ModeloDeDocumento Criar(UniPlusDbContext context)
    {
        string codigo = $"DOC_{Guid.NewGuid().ToString("N")[..12].ToUpperInvariant()}";
        TipoDocumento tipo = TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(codigo, "Tipo para modelo público", null, "OUTROS", ["PDF", "DOCX"], 10 * 1024 * 1024,
            ClassificacaoProtecao: ClassificacaoDeProtecao.Pessoal, FinalidadeTratamento: "Comprovação documental do candidato.",
            HipoteseLegal: HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        context.TiposDocumento.Add(tipo);
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo público", null, tipo.Id)).Value!;
        context.ModelosDeDocumentoDoCadastro.Add(modelo);
        return modelo;
    }

    private static ArquivoDoModeloDeDocumento Confirmar(ModeloDeDocumento modelo, string formato)
    {
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio(formato, "modelo", Clock, TimeSpan.Zero).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag");
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 42, new string('a', 64), Clock.GetUtcNow(), arquivo.ChaveDefinitivaPrevista);
        return arquivo;
    }

    private static async Task ConferirArquivosAsync(ModeloDeDocumentoRepository repositorio, ModeloDeDocumento modelo, params string[] formatos)
    {
        IReadOnlyList<ModeloDeDocumento> lista = await repositorio.ListarAtivosComArquivoCopiadoAsync(default);
        ModeloDeDocumento encontrado = lista.Single(m => m.Id == modelo.Id);
        encontrado.Arquivos.Select(a => a.Formato.Codigo()).Should().BeEquivalentTo(formatos);
    }

    private sealed class RelogioFixo(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }
}
