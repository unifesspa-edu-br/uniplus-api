namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.VersoesDoEnvelopeDeTeste;

/// <summary>
/// Os dois processos publicados em produção são gravados como estão lá: bytes do envelope, resumo registrado e data de
/// publicação. A leitura usa o resumo gravado, e não o recalculado, e a exportação precisa reproduzir a original.
/// </summary>
public sealed class EnvelopesPublicadosEmProducaoGravadosTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const string VersaoDoFormatoHistorica = "0.0.59";

    // Cada caso grava o seu processo no mesmo banco da classe: a variante (um dígito hexadecimal, ver EtapaId) o mantém único.
    private static int _ultimaVarianteUsada = 3;

    private static readonly Dictionary<string, string> HashesRegistrados = new(StringComparer.Ordinal)
    {
        ["psr-publicado-em-producao"] = "bae1a87df1d486d9fe3a5235ce1975e76fcfd908bb6fd18a9d2628b5b2da12d3",
        ["medicina-publicado-em-producao"] = "f2e9014e3517d6a37f7ff05f7032b0cd62541b576c8839c09fbc485f73dca4ae",
    };

    [Theory(DisplayName = "Envelope publicado em produção, gravado com o resumo registrado, é lido e exportado como a exportação original")]
    [InlineData("psr-publicado-em-producao", "bae1a87df1d486d9fe3a5235ce1975e76fcfd908bb6fd18a9d2628b5b2da12d3")]
    [InlineData("medicina-publicado-em-producao", "f2e9014e3517d6a37f7ff05f7032b0cd62541b576c8839c09fbc485f73dca4ae")]
    public async Task EnvelopeGravadoComResumoRegistrado_LeConfereEReproduzAExportacaoOriginal(string assunto, string hashRegistrado)
    {
        (Guid versaoId, Guid processoId, JsonNode original) = await GravarAsync(assunto, hashRegistrado);

        VersaoConfiguracao lida = await LerAsync(versaoId);
        Result<EnvelopeReidratado> reidratado = ExemploDeProcessoSeletivo.Registro.Reidratar(lida);

        lida.HashConfiguracao.Should().Be(hashRegistrado);
        reidratado.IsSuccess.Should().BeTrue($"recusas: {string.Join(", ", reidratado.Errors.Select(e => e.Error.Code))}");
        original["id"] = processoId;
        List<string> diferencas = [];
        ComparacaoDaExportacaoHistorica.Comparar("$", original, Exportar(lida, reidratado), diferencas);
        diferencas.Should().BeEmpty();
    }

    [Theory(DisplayName = "Resumo registrado com um caractere trocado é recusado pela integridade")]
    [InlineData("psr-publicado-em-producao")]
    [InlineData("medicina-publicado-em-producao")]
    public async Task ResumoRegistradoAdulterado_ReidratacaoRecusaPelaIntegridade(string assunto)
    {
        (Guid versaoId, _, _) = await GravarAsync(assunto, ComPrimeiroCaractereTrocado(HashesRegistrados[assunto]));

        Result<EnvelopeReidratado> resultado = ExemploDeProcessoSeletivo.Registro.Reidratar(await LerAsync(versaoId));

        resultado.Error!.Code.Should().Be(ErrosCodecEnvelope.IntegridadeViolada);
    }

    [Theory(DisplayName = "O documento do resultado encontra na versão publicada em produção o que leva sobre o processo e o item")]
    [InlineData("psr-publicado-em-producao", "Processo Seletivo Regular - PSR/2027")]
    [InlineData("medicina-publicado-em-producao", "Processo Seletivo Regular para o curso de Medicina da Unifesspa 2027")]
    public async Task DocumentoDoResultado_NaVersaoPublicadaEmProducao_TemNomeItemEMunicipio(string assunto, string nome)
    {
        (Guid versaoId, _, _) = await GravarAsync(assunto, HashesRegistrados[assunto]);

        ConferirOQueODocumentoLe(await LerAsync(versaoId), nome);
    }

    [Fact(DisplayName = "O documento do resultado encontra o mesmo na versão escrita pelo formato atual")]
    public void DocumentoDoResultado_NaVersaoDoFormatoAtual_TemNomeItemEMunicipio()
    {
        ProcessoSeletivo processo = ExemploDeProcessoSeletivoProcessoRico.ProcessoRico();
        byte[] bytes = ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(ExemploDeProcessoSeletivoEntrada.Entrada(processo)).Bytes;

        ConferirOQueODocumentoLe(ExemploDeProcessoSeletivoEntrada.VersaoDeAbertura(processo, bytes), "PS Rico 2026");
    }

    private static void ConferirOQueODocumentoLe(VersaoConfiguracao versao, string nome)
    {
        ConfiguracaoVigente vigente = Reidratada(versao);
        IdentidadeDoItemDoEdital[] itens =
        [
            .. ProjecaoDosProdutosPrevistos.PreliminaresDaClassificacao(vigente.Configuracao),
            .. ProjecaoDosProdutosPrevistos.DefinitivosDaClassificacao(vigente.Configuracao),
        ];

        itens.Should().NotBeEmpty();
        foreach (IdentidadeDoItemDoEdital item in itens)
        {
            ResultadoNoDocumento resultado = LeituraDosDadosDoDocumento.Resultado(vigente, item.Chave);
            resultado.NomeDoProcesso.Should().Be(nome);
            resultado.NomeDoItem.Should().NotBeNullOrWhiteSpace();
        }

        LeituraDosDadosDoDocumento.CasasDaNota(vigente.Configuracao).Should().BeGreaterThanOrEqualTo(0);
    }

    private static ConfiguracaoVigente Reidratada(VersaoConfiguracao versao)
    {
        Result<EnvelopeReidratado> reidratado = ExemploDeProcessoSeletivo.Registro.Reidratar(versao);
        reidratado.IsSuccess.Should().BeTrue($"recusas: {string.Join(", ", reidratado.Errors.Select(e => e.Error.Code))}");
        EnvelopeReidratado lido = reidratado.Value!;
        return new(versao.Id, versao.NumeroVersao, lido.Configuracao, lido.Dados,
            lido.DadosDeCatalogo.TiposDeAtoCongelados!, lido.DadosDeCatalogo.DadosDerivadosCongelados!, lido);
    }

    private static string ComPrimeiroCaractereTrocado(string hash) => (hash[0] == 'a' ? 'b' : 'a') + hash[1..];

    private async Task<VersaoConfiguracao> LerAsync(Guid versaoId)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        return await db.VersoesConfiguracao.AsNoTracking().SingleAsync(v => v.Id == versaoId);
    }

    private async Task<(Guid VersaoId, Guid ProcessoId, JsonNode Original)> GravarAsync(string assunto, string hashGravado)
    {
        byte[] bytes = Fixture(assunto + ".envelope.json");
        JsonNode original = JsonNode.Parse(Fixture(assunto + ".exportacao.json"))!;
        ProcessoSeletivo processo = ProcessoPublicado(Interlocked.Increment(ref _ultimaVarianteUsada));
        Guid versaoId = Guid.NewGuid();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        db.Add(processo);
        await db.SaveChangesAsync();
        await InserirAsync(db, new(versaoId, processo.Id, original["publicadoEm"]!.GetValue<DateTimeOffset>(), hashGravado, Guid.CreateVersion7()), bytes);
        return (versaoId, processo.Id, original);
    }

    private static Task<int> InserirAsync(UniPlusDbContext db, LinhaGravada v, byte[] bytes)
    {
        string conteudo = Encoding.UTF8.GetString(bytes);
        string hashDoAto = EnvelopeDosBytes(bytes)["hashesEdital"]!["hashSha256"]!.GetValue<string>();
        return db.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.versoes_configuracao
                (id, processo_seletivo_id, numero_versao, vigente_a_partir_de, versao_do_formato, algoritmo_hash,
                 bytes_da_configuracao, conteudo_da_configuracao, hash_configuracao, ato_criador_id, ato_criador_hash,
                 ator_usuario_conta_id)
            VALUES
                ({v.Id}, {v.ProcessoId}, {1}, {v.PublicadoEm}, {VersaoDoFormatoHistorica}, {PerfilCanonicoV1.Instancia.Algoritmo},
                 {bytes}, CAST({conteudo} AS jsonb), {v.Hash}, {v.AtoCriadorId}, {hashDoAto},
                 {ExemploDeProcessoSeletivo.Ator})
            """);
    }

    private static byte[] Fixture(string arquivo) => File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "Canonicalization", "Fixtures", "historicos-prd", arquivo));

    private static JsonObject Exportar(VersaoConfiguracao versao, Result<EnvelopeReidratado> lido)
    {
        Result<VersaoPublicada> publicada = LeituraDaVersaoPublicada.DaVersaoLida(versao, lido, NullLogger.Instance);
        publicada.IsSuccess.Should().BeTrue();
        ProjecaoDaVersaoPublicada projecao = new(new EsquemaDoDocumentoDaConfiguracao(), NullLogger<ProjecaoDaVersaoPublicada>.Instance);
        Result<JsonObject> exportada = projecao.Projetar(publicada.Value!);
        exportada.IsSuccess.Should().BeTrue($"recusa {exportada.Error?.Code}");
        return exportada.Value!;
    }

    private sealed record LinhaGravada(Guid Id, Guid ProcessoId, DateTimeOffset PublicadoEm, string Hash, Guid AtoCriadorId);
}
