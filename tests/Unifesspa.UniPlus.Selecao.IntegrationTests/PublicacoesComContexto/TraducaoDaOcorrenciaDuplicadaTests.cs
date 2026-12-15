namespace Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class TraducaoDaOcorrenciaDuplicadaTests(BancoDasPublicacoesComContexto banco) : IClassFixture<BancoDasPublicacoesComContexto>
{
    [Fact]
    public async Task Gravar_MesmaOcorrencia_TraduzViolacaoDoBanco()
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        await cenario.PrepararAsync(conexao);
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(banco.Conexao).UseSnakeCaseNamingConvention().Options;
        await using MonolitoDbContext contexto = new(opcoes);
        AtoDoProcesso segundo = await GravarDuplicataAsync(contexto, cenario);

        await ConferirRecusaAsync(contexto, segundo);
        (await cenario.ContarAsync(conexao, "publicacoes_com_contexto")).Should().Be(1);
    }

    private static async Task<AtoDoProcesso> GravarDuplicataAsync(MonolitoDbContext contexto, CenarioDasPublicacoesComContexto cenario)
    {
        AtoDoProcessoRepository repositorio = new(contexto);
        await repositorio.AdicionarAsync(CriarAto(cenario));
        await contexto.SaveChangesAsync();
        AtoDoProcesso segundo = CriarAto(cenario);
        await repositorio.AdicionarAsync(segundo);
        return segundo;
    }

    private static async Task ConferirRecusaAsync(MonolitoDbContext contexto, AtoDoProcesso segundo)
    {
        Func<Task> gravar = () => contexto.SaveChangesAsync();
        DbUpdateException excecao = (await gravar.Should().ThrowAsync<DbUpdateException>()).Which;
        PostgresException postgres = excecao.InnerException.Should().BeOfType<PostgresException>().Subject;
        postgres.SqlState.Should().Be("23505");
        postgres.ConstraintName.Should().Be("ux_publicacoes_com_contexto_ocorrencia");
        DomainError? recusa = ConflitoNaGravacaoDoAtoDoProcesso.Traduzir(postgres.ConstraintName, segundo);
        recusa.Should().NotBeNull();
        recusa!.Code.Should().Be(AtoDoProcessoErrorCodes.ProdutoJaPublicado);
        recusa.Message.Should().NotContain("Responsável");
    }

    private static AtoDoProcesso CriarAto(CenarioDasPublicacoesComContexto cenario)
    {
        IdentidadeDoItemDoEdital item = IdentidadeDoItemDoEdital.DaChaveGravada(cenario.Item);
        ContextoDaPublicacao contexto = new(cenario.Chamada, cenario.Versao, cenario.Banca);
        NovoAtoDoProcesso novo = new(Guid.NewGuid(), cenario.Processo, "RESULTADO", "Resultado", "1/2027",
            new DateOnly(2027, 1, 20), "Responsável", "uni", "processo", cenario.Documento, [],
            PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(item, 1, contexto: contexto));
        return AtoDoProcesso.Registrar(novo, DateTimeOffset.UtcNow).Value!;
    }
}
