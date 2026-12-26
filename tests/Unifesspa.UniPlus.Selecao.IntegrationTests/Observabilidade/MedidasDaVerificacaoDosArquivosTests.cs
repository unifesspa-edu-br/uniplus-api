namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Observabilidade;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Observability;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Observabilidade;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>As medidas dos arquivos em verificação, lidas do banco com arquivos em cada situação. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class MedidasDaVerificacaoDosArquivosTests(CascadingFixture fixture)
{
    private const string Quantidade = "uniplus.arquivos.em_verificacao.quantidade";
    private const string IdadeDaMaisAntiga = "uniplus.arquivos.em_verificacao.idade_mais_antiga";

    private const string IdadeDoRetrato = "uniplus.arquivos.amostra.idade";

    // Antes de qualquer arquivo que outro teste deixe no banco, para o mais antigo ser o deste teste.
    private readonly DateTimeOffset _agora = new(DateTimeOffset.UtcNow.Year, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "Só o arquivo em verificação conta, e um novo pedido de verificação não diminui a espera")]
    public async Task Medidas_ComArquivosEmCadaSituacao()
    {
        using MetricasDaVerificacaoDeArquivos metricas = new(new RelogioFixo(_agora));
        using ColetorDeMedidas coletor = new(metricas.Medidor);
        await MedirAsync(metricas);
        double antes = coletor.Ultima(Quantidade);

        await SemearAsync();
        await MedirAsync(metricas);

        coletor.Ultima(Quantidade).Should().Be(antes + 2);
        coletor.Ultima(IdadeDaMaisAntiga).Should().Be((_agora - _agora.AddYears(-10)).TotalSeconds);
        coletor.Ultima(IdadeDoRetrato).Should().Be(0);
        coletor.Coletar(Quantidade).Should().ContainSingle().Which.Etiquetas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem arquivo em verificação, a quantidade e a espera valem zero")]
    public async Task Medidas_SemArquivoEmVerificacao()
    {
        using MetricasDaVerificacaoDeArquivos metricas = new(new RelogioFixo(_agora));
        using ColetorDeMedidas coletor = new(metricas.Medidor);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        // A remoção se desfaz no fim: o banco é comum aos testes.
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync();
        await contexto.Set<ArquivoDaApresentacao>()
            .Where(a => a.Situacao == SituacaoDoArquivoDoCandidato.EmVerificacao).ExecuteDeleteAsync();

        await new AmostragemDosArquivosEmVerificacao(contexto, metricas).ExecutarAsync(CancellationToken.None);

        coletor.Ultima(Quantidade).Should().Be(0);
        coletor.Ultima(IdadeDaMaisAntiga).Should().Be(0);
        await transacao.RollbackAsync();
    }

    [Fact(DisplayName = "A idade do retrato cresce até a próxima medição")]
    public async Task Medidas_IdadeDoRetrato()
    {
        FakeTimeProvider relogio = new(_agora);
        using MetricasDaVerificacaoDeArquivos metricas = new(relogio);
        using ColetorDeMedidas coletor = new(metricas.Medidor);
        await MedirAsync(metricas);

        relogio.Advance(TimeSpan.FromSeconds(90));
        coletor.Ultima(IdadeDoRetrato).Should().Be(90);
        await MedirAsync(metricas);

        coletor.Ultima(IdadeDoRetrato).Should().Be(0);
    }

    [Fact(DisplayName = "A aplicação registra a medição e as medidas")]
    public async Task Medidas_RegistradasNaAplicacao()
    {
        using ColetorDeMedidas coletor = new(fixture.Factory.Services.GetRequiredService<MetricasDaVerificacaoDeArquivos>().Medidor);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();

        await escopo.ServiceProvider.GetRequiredService<AmostragemDosArquivosEmVerificacao>().ExecutarAsync(CancellationToken.None);

        coletor.Coletar(Quantidade).Should().ContainSingle();
    }

    private async Task MedirAsync(MetricasDaVerificacaoDeArquivos metricas)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await new AmostragemDosArquivosEmVerificacao(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), metricas)
            .ExecutarAsync(CancellationToken.None);
    }

    private async Task SemearAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        DocumentoExigido laudo = Laudo();
        ApresentacaoDeDocumento apresentacao = await ApresentacaoNovaAsync(servicos, laudo);
        IDocumentoDaInscricaoRepository documentos = servicos.GetRequiredService<IDocumentoDaInscricaoRepository>();
        await documentos.AdicionarApresentacaoAsync(apresentacao);
        foreach (ArquivoDaApresentacao arquivo in Arquivos(apresentacao, laudo))
        {
            await documentos.AdicionarArquivoAsync(arquivo);
        }

        await servicos.GetRequiredService<IUnitOfWork>().SalvarAlteracoesAsync();
    }

    private static async Task<ApresentacaoDeDocumento> ApresentacaoNovaAsync(IServiceProvider servicos, DocumentoExigido laudo)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await servicos.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        Guid preenchimento = servicos.GetRequiredService<UniPlusDbContext>()
            .PreenchimentosDoFormulario.Local.Single(p => p.InscricaoId == inscricao.Id).Id;

        return ApresentacaoDeDocumento.Criar(inscricao.Id, preenchimento, laudo, null, null).Value!;
    }

    // Os que não contam são mais antigos que os que contam: se contassem, a espera medida seria a deles.
    private IEnumerable<ArquivoDaApresentacao> Arquivos(ApresentacaoDeDocumento apresentacao, DocumentoExigido laudo)
    {
        ArquivoDaApresentacao antigo = Confirmado(apresentacao, laudo, anos: 10);
        antigo.RegistrarPublicacao(new RelogioFixo(_agora));
        ArquivoDaApresentacao verificado = Confirmado(apresentacao, laudo, anos: 11);
        verificado.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        ArquivoDaApresentacao recusado = Confirmado(apresentacao, laudo, anos: 11);
        recusado.RegistrarRecusa(MotivoDeRecusaDoArquivo.FormatoNaoCorresponde).Should().BeTrue();
        ArquivoDaApresentacao retirado = Confirmado(apresentacao, laudo, anos: 11);
        retirado.RegistrarVerificado(1024, new string('b', 64), FormatoPermitido.Pdf).Should().BeTrue();
        // Só o arquivo que já foi apresentado fica guardado como retirado.
        retirado.ApresentarNoFimDoPrazo(_agora.AddYears(-10));
        retirado.Retirar(apresentacao);

        return [antigo, Confirmado(apresentacao, laudo, anos: 9), Pendente(apresentacao, laudo), verificado, recusado, retirado];
    }

    private ArquivoDaApresentacao Confirmado(ApresentacaoDeDocumento apresentacao, DocumentoExigido laudo, int anos)
    {
        ArquivoDaApresentacao arquivo = Pendente(apresentacao, laudo);
        arquivo.Confirmar("\"etag\"", new RelogioFixo(_agora.AddYears(-anos))).IsSuccess.Should().BeTrue();

        return arquivo;
    }

    private static ArquivoDaApresentacao Pendente(ApresentacaoDeDocumento apresentacao, DocumentoExigido laudo) =>
        ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(apresentacao.Id), apresentacao.InscricaoId,
            laudo, "application/pdf", 1024, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;

    private static DocumentoExigido Laudo() => new DocumentoExigidoBuilder()
        .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "LAUDO", "Laudo médico", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal))
        .ComIndeferimento(new IndeferimentoDoDocumento(false, null, []))
        .Construir();
}
