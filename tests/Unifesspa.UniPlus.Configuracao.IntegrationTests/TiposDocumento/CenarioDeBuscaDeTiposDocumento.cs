namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.TiposDocumento;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

internal sealed class CenarioDeBuscaDeTiposDocumento(ConfiguracaoEndpointFixture fixture) : IAsyncDisposable
{
    private readonly List<Guid> _ids = [];
    internal string Codigo { get; } = $"DOC_{Guid.NewGuid():N}".ToUpperInvariant();
    internal string Categoria { get; } = $"CAT_{Guid.NewGuid():N}".ToUpperInvariant();
    internal HttpClient Cliente() => fixture.Factory.CreateClient();

    internal async Task<Guid> CriarAsync(string nome, string? categoria = null, string? codigo = null)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string codigoDoTipo = codigo ?? $"DOC_{Guid.NewGuid():N}".ToUpperInvariant();
        string categoriaDoTipo = categoria ?? Categoria;
        TipoDocumento tipo = CriarComIdPosterior(new DeclaracaoDoTipoDocumento(
            codigoDoTipo, nome, null, categoriaDoTipo, ["PDF"], 10 * 1024 * 1024,
            ClassificacaoProtecao: ClassificacaoDeProtecao.Pessoal,
            FinalidadeTratamento: "Comprovação documental.",
            HipoteseLegal: HipoteseLegalTratamento.CumprimentoObrigacaoLegal));
        _ids.Add(tipo.Id);
        db.TiposDocumento.Add(tipo);
        await db.SaveChangesAsync();
        return tipo.Id;
    }

    // A listagem ordena por Id, e dois Guid v7 do mesmo milissegundo podem sair fora da ordem de criação.
    private TipoDocumento CriarComIdPosterior(DeclaracaoDoTipoDocumento declaracao)
    {
        TipoDocumento tipo;
        do
        {
            tipo = TipoDocumento.Criar(declaracao).Value!;
        }
        while (_ids.Count > 0 && tipo.Id.CompareTo(_ids[^1]) <= 0);

        return tipo;
    }

    public async ValueTask DisposeAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await db.TiposDocumento.IgnoreQueryFilters().Where(t => _ids.Contains(t.Id)).ExecuteDeleteAsync();
    }
}
