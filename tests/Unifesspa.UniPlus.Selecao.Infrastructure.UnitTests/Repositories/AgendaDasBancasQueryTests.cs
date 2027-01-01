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

    [Fact(DisplayName = "A leitura do aviso informa se há participação anterior sem ler links, local ou alterações da sessão")]
    public void ParaAvisar_ConsultaAoBanco_NaoLeOsLinks()
    {
        string sql = Agenda().ParaAvisar(Guid.CreateVersion7()).ToQueryString();

        sql.Should().NotContain("link_da_").And.NotContain("local").And.NotContain("alteracoes_da_sessao");
        sql.Should().Contain("participacao_anterior_id IS NOT NULL");
    }

    [Fact]
    public void Anteriores_DaAvaliacao_DeixaForaAParticipacaoAvisada() =>
        Agenda().Anteriores(Guid.CreateVersion7(), Guid.CreateVersion7()).ToQueryString().Should()
            .Contain("avaliacao_id = @").And.Contain("id <> @").And.NotContain("link_da_");

    [Fact]
    public void VigentesDaSessao_ConsultaAoBanco_DeixaForaAParticipacaoSucedida() =>
        Agenda().VigentesDaSessao(Guid.CreateVersion7()).ToQueryString().Should()
            .Contain("sessao_id = @").And.Contain("NOT EXISTS").And.Contain("participacao_anterior_id");

    [Fact(DisplayName = "Quem ainda não tem registro vem sem número, e o registro que vale é o último feito depois da última alteração da sessão")]
    public void Presencas_DaSessao_TraduzAVigenciaEOUltimoNumero()
    {
        string sql = Agenda().Presencas(Guid.CreateVersion7(), [Guid.CreateVersion7()]).ToQueryString();

        sql.Should().Contain("LEFT JOIN").And.Contain("max(").And.Contain("sessao_id = @");
        sql.Should().MatchRegex(@"\w+\.numero_da_remarcacao = \w+\.numero_da_remarcacao").And.MatchRegex(@"\w+\.numero > \w+\.numero");
    }

    [Fact(DisplayName = "O voto e o parecer que valem vêm só como existência")]
    public void Presencas_DaSessao_TraduzOVotoEOParecerVigentes()
    {
        string sql = Agenda().Presencas(Guid.CreateVersion7(), [Guid.CreateVersion7()]).ToQueryString();

        sql.Should().Contain("selecao.votos_da_avaliacao").And.Contain("selecao.devolucoes_da_avaliacao").And.Contain("parecer_vigente_id IS NOT NULL");
        sql.Should().MatchRegex(@"\w+\.numero >= \w+\.numero_da_votacao").And.NotContain("conteudo").And.NotContain("marcacoes");
    }

    [Fact]
    public void FaltasDasAvaliacoes_ConsultaAoBanco_TrazRegistrosDaAvaliacao() =>
        Agenda().FaltasDasAvaliacoes([Guid.CreateVersion7()]).Skip(0).Take(100).ToQueryString().Should()
            .Contain("situacao_cifrada").And.Contain("avaliacao_id = ANY (").And.Contain("numero_da_remarcacao");

    [Fact(DisplayName = "O que decide a remarcação vem das participações vigentes da sessão")]
    public void RegistrosDaSessao_TraduzOQueDecideARemarcacao()
    {
        string sql = Agenda().RegistrosDaSessao(Guid.CreateVersion7()).ToQueryString();

        sql.Should().Contain("sessao_id = @").And.Contain("participacao_anterior_id").And.Contain("numero_da_remarcacao");
        sql.Should().Contain("selecao.votos_da_avaliacao").And.Contain("parecer_vigente_id IS NOT NULL");
        sql.Should().Contain("situacao_cifrada").And.Contain("situacao_hmac").And.NotContain("motivo_id");
    }

    [Fact]
    public void RegistrosDasParticipacoes_TraduzOFiltroPelasParticipacoes() =>
        Agenda().RegistrosDasParticipacoes([Guid.CreateVersion7()]).ToQueryString().Should()
            .Contain("= ANY (").And.Contain("numero_da_remarcacao").And.Contain("situacao_cifrada");

    [Fact]
    public void IdentificarSessoes_Reconciliacao_TraduzEscopoEIncluiAsJaAcompanhadas()
    {
        string sql = Reconciliador().IdentificarSessoes(Guid.CreateVersion7(), Guid.CreateVersion7(),
            [Guid.CreateVersion7()], DateTimeOffset.UtcNow).ToQueryString();

        sql.Should().Contain("processo_seletivo_id = @").And.Contain("banca_id = @").And.Contain("id = ANY (");
        sql.Should().Contain("selecao.revisoes_de_convites_da_sessao").And.Contain("termina_em > @").And.Contain("participacao_anterior_id");
    }

    [Fact]
    public void LerSelecionadas_Reconciliacao_TraduzSituacaoSemTrazerLinks()
    {
        string sql = Reconciliador().LerSelecionadas(Guid.CreateVersion7(), Guid.CreateVersion7(),
            [Guid.CreateVersion7()], DateTimeOffset.UtcNow).ToQueryString();

        sql.Should().Contain("processo_seletivo_id = @").And.Contain("banca_id = @").And.Contain("CASE");
        sql.Should().Contain("numero_da_remarcacao").And.Contain("versao_da_sessao").And.Contain("participacao_anterior_id");
        sql.Should().NotContain("link_da_").And.NotContain("email");
    }

    private ReconciliacaoDosConvitesDaAgenda Reconciliador() =>
        new(_contexto, new ComposicaoDaBancaRepository(_contexto, Options.Create(new TravaDoProcessoOptions())), Agenda(), TimeProvider.System);

    public void Dispose() => _contexto.Dispose();

    private AgendaDasBancasRepository Agenda() => new(_contexto, Options.Create(new TravaDoProcessoOptions()), ProtecaoDaAgendaDeTeste.Cifra, ProtecaoDaAgendaDeTeste.Indice);

    private sealed class Contexto(DbContextOptions<Contexto> options) : UniPlusDbContext(options)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
