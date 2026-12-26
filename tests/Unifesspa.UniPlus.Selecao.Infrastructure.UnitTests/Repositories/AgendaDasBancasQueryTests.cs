namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Repositories;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class AgendaDasBancasQueryTests : IDisposable
{
    private readonly Contexto _contexto = new(new DbContextOptionsBuilder<Contexto>()
        .UseNpgsql("Host=modelo-sem-banco;Database=modelo").UseSnakeCaseNamingConvention().Options);

    [Fact(DisplayName = "A participação que vale é a que nenhuma outra sucedeu, em qualquer sessão, e quem não tem sessão também vem")]
    public void NaAgenda_ConsultaAoBanco_TraduzAParticipacaoVigente()
    {
        string sql = Agenda().NaAgenda(new(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7()), [Guid.CreateVersion7()]).ToQueryString();

        sql.Should().MatchRegex(@"NOT EXISTS \(\s*SELECT 1\s*FROM selecao\.participantes_da_sessao AS (\w+)\s*WHERE \1\.participacao_anterior_id = \w+\.id\)");
        sql.Should().Contain("LEFT JOIN selecao.sessoes_da_banca").And.Contain("banca_id = @").And.Contain("chamada_id = @");
    }

    [Fact(DisplayName = "Quem ainda não tem registro vem sem número, e o registro que vale é o último feito depois da última alteração da sessão")]
    public void Presencas_DaSessao_TraduzAVigenciaEOUltimoNumero()
    {
        string sql = Agenda().Presencas(Guid.CreateVersion7(), [Guid.CreateVersion7()]).ToQueryString();

        sql.Should().Contain("LEFT JOIN").And.Contain("max(").And.Contain("sessao_id = @");
        sql.Should().MatchRegex(@"\w+\.numero_da_alteracao = \w+\.numero_da_ultima_alteracao").And.MatchRegex(@"\w+\.numero > \w+\.numero");
    }

    [Fact(DisplayName = "O voto e o parecer que valem vêm só como existência, sem trazer conteúdo cifrado")]
    public void Presencas_DaSessao_TraduzOVotoEOParecerVigentes()
    {
        string sql = Agenda().Presencas(Guid.CreateVersion7(), [Guid.CreateVersion7()]).ToQueryString();

        sql.Should().Contain("selecao.votos_da_avaliacao").And.Contain("selecao.devolucoes_da_avaliacao").And.Contain("parecer_vigente_id IS NOT NULL");
        sql.Should().MatchRegex(@"\w+\.numero >= \w+\.numero_da_votacao").And.NotContain("conteudo").And.NotContain("marcacoes");
    }

    [Fact]
    public void FaltasDaAvaliacao_ConsultaAoBanco_TraduzOFiltroPelaAvaliacaoEPelaSituacao() =>
        Agenda().FaltasDaAvaliacao(Guid.CreateVersion7()).ToQueryString().Should()
            .Contain("situacao = 'FALTA'").And.Contain("avaliacao_id = @").And.Contain("numero_da_ultima_alteracao");

    [Fact(DisplayName = "O que decide a remarcação vem das participações vigentes da sessão, sem trazer conteúdo cifrado")]
    public void RegistrosDaSessao_TraduzOQueDecideARemarcacao()
    {
        string sql = Agenda().RegistrosDaSessao(Guid.CreateVersion7()).ToQueryString();

        sql.Should().Contain("sessao_id = @").And.Contain("participacao_anterior_id").And.Contain("numero_da_ultima_alteracao");
        sql.Should().Contain("selecao.votos_da_avaliacao").And.Contain("parecer_vigente_id IS NOT NULL");
        sql.Should().NotContain("cifrad").And.NotContain("conteudo").And.NotContain("motivo_id");
    }

    [Fact]
    public void RegistrosDasParticipacoes_TraduzOFiltroPelasParticipacoes() =>
        Agenda().RegistrosDasParticipacoes([Guid.CreateVersion7()]).ToQueryString().Should()
            .Contain("= ANY (").And.Contain("numero_da_ultima_alteracao").And.NotContain("cifrad");

    public void Dispose() => _contexto.Dispose();

    private AgendaDasBancasRepository Agenda() => new(_contexto, Options.Create(new TravaDoProcessoOptions()));

    private sealed class Contexto(DbContextOptions<Contexto> options) : UniPlusDbContext(options)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
