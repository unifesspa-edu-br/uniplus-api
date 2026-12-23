namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O arquivo confirmado de uma fase qualquer do processo, gravado direto no banco, para o teste do que não é da fase da rota.</summary>
internal static class DocumentoDaFaseNoBanco
{
    public static async Task<Guid> GravarConfirmadoAsync(IServiceProvider servicos, Guid processoId, Guid faseId)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendenteDaFase(
            processoId, faseId, "resultado.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('e', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.DocumentosAPublicar.Add(documento);
        await banco.SaveChangesAsync();

        return documento.Id;
    }
}
