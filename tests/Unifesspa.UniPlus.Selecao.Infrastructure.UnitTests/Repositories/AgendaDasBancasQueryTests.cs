namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Repositories;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class AgendaDasBancasQueryTests
{
    [Fact(DisplayName = "A participação que vale é a que nenhuma outra sucedeu, em qualquer sessão, e quem não tem sessão também vem")]
    public void NaAgenda_ConsultaAoBanco_TraduzAParticipacaoVigente()
    {
        using Contexto contexto = new(new DbContextOptionsBuilder<Contexto>()
            .UseNpgsql("Host=modelo-sem-banco;Database=modelo").UseSnakeCaseNamingConvention().Options);
        AgendaDasBancasRepository agenda = new(contexto, Options.Create(new TravaDoProcessoOptions()));

        string sql = agenda.NaAgenda(new(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7()), [Guid.CreateVersion7()]).ToQueryString();

        sql.Should().MatchRegex(@"NOT EXISTS \(\s*SELECT 1\s*FROM selecao\.participantes_da_sessao AS (\w+)\s*WHERE \1\.participacao_anterior_id = \w+\.id\)");
        sql.Should().Contain("LEFT JOIN selecao.sessoes_da_banca").And.Contain("banca_id = @").And.Contain("chamada_id = @");
    }

    private sealed class Contexto(DbContextOptions<Contexto> options) : UniPlusDbContext(options)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
