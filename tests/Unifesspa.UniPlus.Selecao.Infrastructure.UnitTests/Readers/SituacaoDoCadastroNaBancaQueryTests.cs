namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Readers;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

public sealed class SituacaoDoCadastroNaBancaQueryTests
{
    [Theory]
    [InlineData(SituacaoDoCadastroNaBanca.Disponivel)]
    [InlineData(SituacaoDoCadastroNaBanca.EmAnalise)]
    [InlineData(SituacaoDoCadastroNaBanca.Concluida)]
    public void NaSituacao_ConsultaAoBanco_TraduzOCalculoDaSituacao(SituacaoDoCadastroNaBanca situacao)
    {
        using Contexto contexto = CriarContexto();

        string sql = contexto.AvaliacoesDaConvocacao.Where(AvaliacaoDaConvocacao.NaSituacao(situacao)).ToQueryString();

        sql[sql.IndexOf("WHERE", StringComparison.Ordinal)..].Should().Contain("parecer_vigente_id IS N");
        sql.Should().NotMatchRegex(@"\ba\.situacao\b", "a situação do cadastro é calculada e não tem coluna");
    }

    private static Contexto CriarContexto() => new(new DbContextOptionsBuilder<Contexto>()
        .UseNpgsql("Host=modelo-sem-banco;Database=modelo").UseSnakeCaseNamingConvention().Options);

    private sealed class Contexto(DbContextOptions<Contexto> options) : UniPlusDbContext(options)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
