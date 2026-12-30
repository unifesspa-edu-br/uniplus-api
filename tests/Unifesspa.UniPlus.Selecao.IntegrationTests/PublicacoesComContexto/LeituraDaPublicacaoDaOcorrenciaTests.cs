namespace Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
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

    [Fact]
    public async Task ListarDoProcesso_AtosPersistidos_IsolaProcessosSemRastreamento()
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        (CenarioDasPublicacoesComContexto cenario, CenarioDasPublicacoesComContexto outro, Identificadores ids) =
            await PrepararPublicacoesAsync(conexao);
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(banco.Conexao).UseSnakeCaseNamingConvention().Options;
        await using MonolitoDbContext contexto = new(opcoes);
        AtoDoProcessoRepository repositorio = new(contexto);
        IReadOnlyList<AtoDoProcesso> atos = await repositorio.ListarDoProcessoAsync(cenario.Processo);
        ConferirAtosDoProcesso(atos, contexto, cenario, ids);
        IReadOnlyList<AtoDoProcesso> isolados = await repositorio.ListarDoProcessoAsync(outro.Processo);
        isolados.Should().OnlyContain(ato => ato.ProcessoSeletivoId == outro.Processo);
        isolados.Should().Contain(ato => ato.Id == ids.OutroProcesso);
        isolados.Should().NotContain(ato => ato.Id == ids.Original || ato.Id == ids.Primeira);
        contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    [Fact]
    public async Task ListarDoProcesso_IdentidadesNaColunaAnterior_PreservaPapelEAusenciaDeclarada()
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        await cenario.PrepararAsync(conexao);
        Guid resultadoId = Guid.NewGuid();
        Guid avisoId = Guid.NewGuid();
        await InserirIdentidadesAnterioresAsync(conexao, cenario, resultadoId, avisoId);
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(banco.Conexao).UseSnakeCaseNamingConvention().Options;
        await using MonolitoDbContext contexto = new(opcoes);
        IReadOnlyList<AtoDoProcesso> atos = await new AtoDoProcessoRepository(contexto).ListarDoProcessoAsync(cenario.Processo);
        ConferirIdentidadesAnteriores(atos, cenario.Item, resultadoId, avisoId);
        contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    private static void ConferirIdentidadesAnteriores(IReadOnlyList<AtoDoProcesso> atos, string item, Guid resultadoId, Guid avisoId)
    {
        atos.Single(ato => ato.Id == resultadoId).ItemDoEdital.Should().Be(item);
        IdentidadeDoItemDoEdital.DaChaveGravada(atos.Single(ato => ato.Id == resultadoId).ItemDoEdital!).Papel
            .Should().Be(PapelDaPublicacaoPrevista.Preliminar);
        IdentidadeDoItemDoEdital.DaChaveGravada(atos.Single(ato => ato.Id == avisoId).ItemDoEdital!).Papel.Should().BeNull();
    }

    [Fact]
    public async Task ListarDoProcesso_DivulgacaoPersistida_NaoAlteraLinhaNemDocumentos()
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        await cenario.PrepararAsync(conexao);
        Guid atoId = Guid.NewGuid();
        await InserirIdentidadePersistidaAsync(conexao, cenario, atoId);
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(banco.Conexao).UseSnakeCaseNamingConvention().Options;
        await GravarDivulgacaoAsync(opcoes, cenario.Processo, atoId);
        string antes = await EstadoDaDivulgacaoAsync(opcoes, cenario.Processo);
        await LerAtosPersistidosAsync(opcoes, cenario.Processo, atoId);
        string depois = await EstadoDaDivulgacaoAsync(opcoes, cenario.Processo);
        depois.Should().Be(antes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LerDivulgacao_PapelAusenteOuNulo_LeComoNulo(bool ausente)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        await cenario.PrepararAsync(conexao);
        Guid atoId = Guid.NewGuid();
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(banco.Conexao).UseSnakeCaseNamingConvention().Options;
        await GravarDivulgacaoAsync(opcoes, cenario.Processo, atoId, PapelDaPublicacaoPrevista.Preliminar);
        await ConfigurarPapelNoBancoAsync(opcoes, cenario.Processo, ausente);
        await ConferirPapelGravadoAsync(conexao, cenario.Processo, ausente);
        await using MonolitoDbContext contexto = new(opcoes);
        CertameDivulgado divulgado = await contexto.Set<CertameDivulgado>().AsNoTracking().SingleAsync(item => item.Id == cenario.Processo);
        divulgado.AtosDivulgados.Should().ContainSingle().Which.PapelDaPublicacao.Should().BeNull();
    }

    private static async Task ConferirPapelGravadoAsync(NpgsqlConnection conexao, Guid processo, bool ausente)
    {
        await using NpgsqlCommand comando = new("SELECT (atos_divulgados -> 0)::text FROM selecao.certames_divulgados WHERE id = @id", conexao);
        comando.Parameters.AddWithValue("id", processo);
        string json = (string)(await comando.ExecuteScalarAsync())!;
        using JsonDocument documento = JsonDocument.Parse(json);
        bool presente = documento.RootElement.TryGetProperty("PapelDaPublicacao", out JsonElement papel);
        presente.Should().Be(!ausente);
        if (presente)
        {
            papel.ValueKind.Should().Be(JsonValueKind.Null);
        }
    }

    private static async Task ConfigurarPapelNoBancoAsync(DbContextOptions<MonolitoDbContext> opcoes, Guid processo, bool ausente)
    {
        await using MonolitoDbContext contexto = new(opcoes);
        if (ausente)
        {
            await contexto.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.certames_divulgados SET atos_divulgados = (SELECT jsonb_agg(ato - 'PapelDaPublicacao' ORDER BY pos) FROM jsonb_array_elements(atos_divulgados) WITH ORDINALITY AS itens(ato,pos)) WHERE id = {processo}");
        }
        else
        {
            await contexto.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.certames_divulgados SET atos_divulgados = (SELECT jsonb_agg(jsonb_set(ato, '{{PapelDaPublicacao}}', 'null'::jsonb, true) ORDER BY pos) FROM jsonb_array_elements(atos_divulgados) WITH ORDINALITY AS itens(ato,pos)) WHERE id = {processo}");
        }
    }

    private static Task InserirIdentidadePersistidaAsync(NpgsqlConnection conexao, CenarioDasPublicacoesComContexto cenario, Guid atoId) =>
        CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(atoId)
            + $"UPDATE selecao.atos_do_processo SET item_do_edital = '{cenario.Item}', ciclo_do_item = 1 WHERE id = '{atoId}';");

    private static async Task GravarDivulgacaoAsync(DbContextOptions<MonolitoDbContext> opcoes, Guid processo, Guid atoId, PapelDaPublicacaoPrevista? papel = null)
    {
        DateTimeOffset instante = DateTimeOffset.UnixEpoch;
        CertameDivulgado divulgado = CertameDivulgado.Criar(processo, new(1, atoId, new string('a', 64), "13", "{}", instante),
            new FacetasDoCertameDivulgado("certame-" + processo, "Certame", "1", [], instante, instante.AddDays(1)));
        divulgado.AbrirEntradaDoAto(new AtoADivulgar(atoId, 1, "Resultado", "1", null, null, new DateOnly(2020, 1, 1), papel));
        DocumentoDivulgado documento = new(PapelDoDocumentoDivulgado.Principal, "resultado.pdf", "application/pdf", 100, new string('a', 64), "https://acervo.example/resultado.pdf");
        divulgado.RegistrarEnderecos(atoId, documento.UrlDownload, [documento]).Should().BeTrue();
        await using MonolitoDbContext contexto = new(opcoes);
        contexto.Set<CertameDivulgado>().Add(divulgado);
        await contexto.SaveChangesAsync();
    }

    private static async Task<string> EstadoDaDivulgacaoAsync(DbContextOptions<MonolitoDbContext> opcoes, Guid processo)
    {
        await using MonolitoDbContext contexto = new(opcoes);
        CertameDivulgado divulgado = await contexto.Set<CertameDivulgado>().AsNoTracking().SingleAsync(item => item.Id == processo);
        divulgado.VersaoProjecao.Should().Be("13");
        divulgado.AtosDivulgados.Should().ContainSingle().Which.Documentos.Should().ContainSingle()
            .Which.Nome.Should().Be("resultado.pdf");
        return JsonSerializer.Serialize(divulgado);
    }

    private static async Task LerAtosPersistidosAsync(DbContextOptions<MonolitoDbContext> opcoes, Guid processo, Guid atoId)
    {
        await using MonolitoDbContext contexto = new(opcoes);
        IReadOnlyList<AtoDoProcesso> atos = await new AtoDoProcessoRepository(contexto).ListarDoProcessoAsync(processo);
        atos.Should().Contain(ato => ato.Id == atoId);
        contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    private static Task InserirIdentidadesAnterioresAsync(NpgsqlConnection conexao, CenarioDasPublicacoesComContexto cenario, Guid resultado, Guid aviso)
    {
        string itemAviso = IdentidadeDoItemDoEdital.DaFase(Guid.NewGuid(), "AVISO", null).Chave;
        string sql = cenario.InserirAto(resultado) + cenario.InserirAto(aviso)
            + $"UPDATE selecao.atos_do_processo SET item_do_edital = '{cenario.Item}', ciclo_do_item = 1 WHERE id = '{resultado}';"
            + $"UPDATE selecao.atos_do_processo SET item_do_edital = '{itemAviso}', ciclo_do_item = 1 WHERE id = '{aviso}';";
        return CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, sql);
    }

    private static async Task<(CenarioDasPublicacoesComContexto, CenarioDasPublicacoesComContexto, Identificadores)> PrepararPublicacoesAsync(NpgsqlConnection conexao)
    {
        CenarioDasPublicacoesComContexto cenario = new();
        CenarioDasPublicacoesComContexto outro = new();
        await cenario.PrepararAsync(conexao);
        await outro.PrepararAsync(conexao);
        Identificadores ids = new();
        await InserirPublicacoesAsync(conexao, cenario, outro, ids);
        return (cenario, outro, ids);
    }

    private static void ConferirAtosDoProcesso(IReadOnlyList<AtoDoProcesso> atos, MonolitoDbContext contexto,
        CenarioDasPublicacoesComContexto cenario, Identificadores ids)
    {
        atos.Should().OnlyContain(ato => ato.ProcessoSeletivoId == cenario.Processo);
        atos.Should().NotContain(ato => ato.Id == ids.OutroProcesso);
        atos.Single(ato => ato.Id == ids.Original).PublicacaoComContexto!.Item.Chave.Should().Be(cenario.Item);
        atos.Single(ato => ato.Id == ids.Primeira).AtoCorrigidoId.Should().Be(ids.Original);
        contexto.ChangeTracker.Entries().Should().BeEmpty();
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
