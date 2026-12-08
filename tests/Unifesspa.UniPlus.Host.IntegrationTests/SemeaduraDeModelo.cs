namespace Unifesspa.UniPlus.Host.IntegrationTests;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

internal static class SemeaduraDeModelo
{
    private static readonly TimeProvider Relogio = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    internal static async Task<Guid> SemearTipoAsync(IServiceProvider services)
    {
        await using AsyncServiceScope escopo = services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        TipoDocumento tipo = NovoTipo();
        db.TiposDocumento.Add(tipo);
        await db.SaveChangesAsync();
        return tipo.Id;
    }

    internal static async Task<Guid> SemearModeloAsync(IServiceProvider services, Guid tipoId)
    {
        await using AsyncServiceScope escopo = services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ModeloDeDocumento modelo = NovoModelo(tipoId);
        db.ModelosDeDocumentoDoCadastro.Add(modelo);
        await db.SaveChangesAsync();
        return modelo.Id;
    }

    private static TipoDocumento NovoTipo() => TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(
        $"DOC_{Guid.NewGuid():N}"[..16].ToUpperInvariant(), "Tipo de teste", null, "OUTROS", "pdf", 10, null,
        ClassificacaoProtecao: ClassificacaoDeProtecao.Pessoal, FinalidadeTratamento: "Comprovação documental.",
        HipoteseLegal: HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;

    private static ModeloDeDocumento NovoModelo(Guid tipoId)
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new($"Modelo {Guid.NewGuid():N}", null, tipoId)).Value!;
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo.pdf", Relogio, TimeSpan.FromHours(1)).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag").IsSuccess.Should().BeTrue();
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 42, new string('a', 64), Relogio.GetUtcNow(), arquivo.ChaveDefinitivaPrevista).Should().BeTrue();
        return modelo;
    }

}
