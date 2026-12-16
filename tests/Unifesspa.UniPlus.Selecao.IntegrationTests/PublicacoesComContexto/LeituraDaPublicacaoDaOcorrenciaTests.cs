namespace Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class LeituraDaPublicacaoDaOcorrenciaTests(BancoDasPublicacoesComContexto banco) : IClassFixture<BancoDasPublicacoesComContexto>
{
    [Fact]
    public async Task ListarPublicacaoDaOcorrencia_ComOcorrenciasDistintas_DevolveSomenteACadeiaPedida()
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        CenarioDasPublicacoesComContexto outro = new();
        await cenario.PrepararAsync(conexao);
        await outro.PrepararAsync(conexao);
        Identificadores identificadores = new();
        await InserirPublicacoesAsync(conexao, cenario, outro, identificadores);
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(banco.Conexao).UseSnakeCaseNamingConvention().Options;
        await using MonolitoDbContext contexto = new(opcoes);
        AtoDoProcessoRepository repositorio = new(contexto);
        IdentidadeDoItemDoEdital item = IdentidadeDoItemDoEdital.DaChaveGravada(cenario.Item);

        await ConferirOcorrenciasAsync(repositorio, cenario, outro, identificadores, item);
    }

    private static async Task ConferirOcorrenciasAsync(AtoDoProcessoRepository repositorio, CenarioDasPublicacoesComContexto cenario,
        CenarioDasPublicacoesComContexto outro, Identificadores identificadores, IdentidadeDoItemDoEdital item)
    {
        IReadOnlyList<AtoDoProcesso> cadeia = await repositorio.ListarPublicacaoDaOcorrenciaAsync(cenario.Processo, item, cenario.Chamada, cenario.Banca, 1);
        cadeia.Select(a => a.Id).Should().Equal(identificadores.Original, identificadores.Primeira, identificadores.Segunda);
        cadeia[0].Anexos.Select(a => (a.DocumentoAPublicarId, a.NomeDeExibicao)).Should().Equal((cenario.Documento, "Original.pdf"));
        cadeia[1].Anexos.Select(a => (a.DocumentoAPublicarId, a.NomeDeExibicao)).Should().Equal((cenario.Documento, "Correcao.pdf"));
        (await repositorio.ListarPublicacaoDaOcorrenciaAsync(cenario.Processo, item, cenario.Chamada, null, 1)).Select(a => a.Id).Should().Equal(identificadores.Consolidado);
        (await repositorio.ListarPublicacaoDaOcorrenciaAsync(cenario.Processo, item, cenario.Chamada, cenario.Banca, 2)).Select(a => a.Id).Should().Equal(identificadores.OutroCiclo);
        (await repositorio.ListarPublicacaoDaOcorrenciaAsync(outro.Processo, item, cenario.Chamada, null, 1)).Should().BeEmpty();
        (await repositorio.ListarPublicacaoDaOcorrenciaAsync(outro.Processo, item, outro.Chamada, null, 1)).Select(a => a.Id).Should().Equal(identificadores.OutroProcesso);
        (await repositorio.ListarPublicacaoDaOcorrenciaAsync(cenario.Processo, item, identificadores.Chamada, cenario.Banca, 1)).Select(a => a.Id).Should().Equal(identificadores.OutraChamada);
        (await repositorio.ListarPublicacaoDaOcorrenciaAsync(cenario.Processo, item, Guid.NewGuid(), cenario.Banca, 1)).Should().BeEmpty();
        IdentidadeDoItemDoEdital outroItem = IdentidadeDoItemDoEdital.DaChaveGravada(outro.Item);
        (await repositorio.ListarPublicacaoDaOcorrenciaAsync(cenario.Processo, outroItem, cenario.Chamada, cenario.Banca, 1)).Select(a => a.Id).Should().Equal(identificadores.OutroItem);
    }

    private static Task InserirPublicacoesAsync(NpgsqlConnection conexao, CenarioDasPublicacoesComContexto cenario,
        CenarioDasPublicacoesComContexto outro, Identificadores ids) => CenarioDasPublicacoesComContexto.ExecutarAsync(conexao,
            cenario.InserirAto(ids.Original) + cenario.InserirPublicacao(ids.Original, cenario.Banca)
            + Correcao(cenario, ids.Primeira, ids.Original) + Correcao(cenario, ids.Segunda, ids.Primeira)
            + Anexo(cenario, ids.Original, "Original.pdf") + Anexo(cenario, ids.Primeira, "Correcao.pdf")
            + cenario.InserirAto(ids.OutroItem) + cenario.InserirPublicacao(ids.OutroItem, cenario.Banca).Replace(cenario.Item, outro.Item, StringComparison.Ordinal)
            + cenario.InserirAto(ids.Consolidado) + cenario.InserirPublicacao(ids.Consolidado)
            + cenario.InserirAto(ids.OutraChamada) + cenario.InserirPublicacao(ids.OutraChamada, cenario.Banca).Replace(cenario.Chamada.ToString(), ids.Chamada.ToString(), StringComparison.Ordinal)
            + cenario.InserirAto(ids.OutroCiclo) + cenario.InserirPublicacao(ids.OutroCiclo, cenario.Banca, 2).Replace(", NULL);", $", '{ids.Original}');", StringComparison.Ordinal)
            + outro.InserirAto(ids.OutroProcesso) + outro.InserirPublicacao(ids.OutroProcesso).Replace(outro.Item, cenario.Item, StringComparison.Ordinal));

    private sealed class Identificadores
    {
        internal Guid Original { get; } = Guid.NewGuid();
        internal Guid Primeira { get; } = Guid.NewGuid();
        internal Guid Segunda { get; } = Guid.NewGuid();
        internal Guid Consolidado { get; } = Guid.NewGuid();
        internal Guid OutraChamada { get; } = Guid.NewGuid();
        internal Guid Chamada { get; } = Guid.NewGuid();
        internal Guid OutroCiclo { get; } = Guid.NewGuid();
        internal Guid OutroProcesso { get; } = Guid.NewGuid();
        internal Guid OutroItem { get; } = Guid.NewGuid();
    }

    private static string Anexo(CenarioDasPublicacoesComContexto cenario, Guid ato, string nome) => $"""
        INSERT INTO selecao.anexos_do_ato_do_processo
            (id, ato_do_processo_id, documento_a_publicar_id, nome_de_exibicao, ordem, created_at)
        VALUES ('{Guid.NewGuid()}', '{ato}', '{cenario.Documento}', '{nome}', 0, now());
        """;

    private static string Correcao(CenarioDasPublicacoesComContexto cenario, Guid ato, Guid corrigido) =>
        cenario.InserirAto(ato).Replace("documento_principal_id, created_at)", "documento_principal_id, ato_corrigido_id, motivo_da_correcao, created_at)", StringComparison.Ordinal)
            .Replace($"'{cenario.Documento}', now());", $"'{cenario.Documento}', '{corrigido}', 'Correção', now());", StringComparison.Ordinal);
}
