namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>
/// Registra no cadastro de ofertas de curso, como a configuração faz, a oferta que o documento do rascunho cita: a publicação por
/// rascunho confere a oferta no cadastro, o que o semeador relacional do processo não faz.
/// </summary>
internal static class OfertaDoCadastroDeTeste
{
    private const string CodigoDoMunicipio = "1504208";

    public static async Task<string> SemearAsync(IServiceProvider servicos, Guid unidadeId)
    {
        string sufixo = Guid.CreateVersion7().ToString("N")[^8..].ToUpperInvariant();
        string codigo = $"OFERTA_PUBLICACAO_{sufixo}";
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext config = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        AdicionarOferta(config, unidadeId, sufixo, codigo);
        await config.SaveChangesAsync();
        await config.AprovarCatalogoAsync();

        return codigo;
    }
    private static void AdicionarOferta(UniPlusDbContext config, Guid unidadeId, string sufixo, string codigo)
    {
        Curso curso = Curso.Criar($"MED{sufixo}", "Medicina", "Bacharelado", "Graduação", "SAUDE_E_BIOLOGICAS").Value!;
        LocalOferta local = LocalOferta.Criar(new("CAMPUS_SEDE", null, CodigoDoMunicipio, "Marabá", "PA", null, null), DateTimeOffset.UtcNow).Value!;
        UnidadeOfertante unidade = UnidadeOfertante.Criar(unidadeId, $"CEPS{sufixo}", "Centro de Processos Seletivos", nameof(TipoUnidade.Centro)).Value!;
        OfertaCurso oferta = OfertaCurso.Criar(
            curso.Id, local.Id, unidade, new DeclaracaoDaOfertaDeCurso(codigo, "REGULAR", null, "EXTENSIVO", "REGULAR", ["MATUTINO"])).Value!;
        config.Cursos.Add(curso);
        config.LocaisOferta.Add(local);
        config.OfertasCurso.Add(oferta);
    }

}
