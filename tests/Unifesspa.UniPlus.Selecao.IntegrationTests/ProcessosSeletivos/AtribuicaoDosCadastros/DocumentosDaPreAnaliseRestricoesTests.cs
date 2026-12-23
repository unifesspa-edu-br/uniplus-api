namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>O que o banco aceita e recusa no registro dos documentos lidos na conclusão da pré-análise.</summary>
[Trait("Category", "Integration")]
public sealed class DocumentosDaPreAnaliseRestricoesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    // Inclui a cópia de uma linha válida com os campos informados trocados, para violar uma restrição de cada vez.
    private const string CopiarDocumento = "INSERT INTO selecao.documentos_da_pre_analise SELECT (jsonb_populate_record(t, to_jsonb(t) || {1}::jsonb)).* FROM selecao.documentos_da_pre_analise t WHERE t.id = {0}";

    [Theory]
    [InlineData("inexistente")]
    [InlineData("de outra inscrição")]
    [InlineData("fora dos conferidos")]
    public async Task Incluir_DocumentoComComprovanteQueNaoVale_Recusa(string qual)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ConclusaoComDocumentosDeTeste caso = await ConclusaoComDocumentosDeTeste.IncluirAsync(cenario);
        Dictionary<string, Guid> troca = new()
        {
            ["id"] = Guid.CreateVersion7(),
            ["exigencia_id"] = Guid.CreateVersion7(),
            ["comprovante_id"] = Comprovante(caso.Comprovantes, qual),
        };

        await ConferirRecusaAsync(cenario, await caso.DocumentoDaPrimeiraAsync(null), troca, "ck_documentos_da_pre_analise_comprovante");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(ConclusaoComDocumentosDeTeste.Membro)]
    public async Task Incluir_DocumentoRepetidoNaConclusao_Recusa(string? ocorrencia)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ConclusaoComDocumentosDeTeste caso = await ConclusaoComDocumentosDeTeste.IncluirAsync(cenario);
        Dictionary<string, Guid> troca = new() { ["id"] = Guid.CreateVersion7() };

        await ConferirRecusaAsync(cenario, await caso.DocumentoDaPrimeiraAsync(ocorrencia), troca,
            "ux_documentos_da_pre_analise_exigencia_ocorrencia");
    }

    [Fact]
    public async Task Concluir_DepoisDeReaberta_GravaOutroRegistroEPreservaOAnterior()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ConclusaoComDocumentosDeTeste caso = await ConclusaoComDocumentosDeTeste.IncluirAsync(cenario);
        IReadOnlyList<string> anteriores = await caso.DocumentosAsync(caso.Primeira.Id);
        await caso.ReabrirAsync(caso.Primeira);

        ConclusaoDaPreAnalise segunda = await caso.ConcluirEGravarAsync(caso.Primeira);

        segunda.Numero.Should().Be(2);
        anteriores.Should().HaveCount(2);
        (await caso.DocumentosAsync(segunda.Id)).Should().HaveCount(2).And.NotIntersectWith(anteriores);
        (await caso.DocumentosAsync(caso.Primeira.Id)).Should().Equal(anteriores);
    }

    [Theory]
    [InlineData("UPDATE selecao.documentos_da_pre_analise SET id = id")]
    [InlineData("DELETE FROM selecao.documentos_da_pre_analise")]
    [InlineData("TRUNCATE selecao.documentos_da_pre_analise")]
    public async Task Alterar_DocumentoGravado_Recusa(string sql)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await ConclusaoComDocumentosDeTeste.IncluirAsync(cenario);

        PostgresException recusa = (await FluentActions.Awaiting(() => cenario.Contexto.Database.ExecuteSqlRawAsync(sql))
            .Should().ThrowAsync<PostgresException>()).Which;

        (recusa.SqlState, recusa.TableName).Should().Be(("23514", "documentos_da_pre_analise"));
    }

    private static Guid Comprovante(ComprovantesDaPreAnalise comprovantes, string qual) => qual switch
    {
        "inexistente" => comprovantes.Inexistente,
        "de outra inscrição" => comprovantes.DeOutraInscricao,
        _ => comprovantes.NaoConferido,
    };

    private static async Task ConferirRecusaAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, Guid origem, Dictionary<string, Guid> troca, string restricao) =>
        (await FluentActions.Awaiting(() => cenario.Contexto.Database
                .ExecuteSqlRawAsync(CopiarDocumento, origem, JsonSerializer.Serialize(troca)))
            .Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be(restricao);
}
