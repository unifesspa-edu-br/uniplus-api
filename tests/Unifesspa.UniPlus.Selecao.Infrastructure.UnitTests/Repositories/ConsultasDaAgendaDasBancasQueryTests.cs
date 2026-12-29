namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Repositories;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

public sealed class ConsultasDaAgendaDasBancasQueryTests : IDisposable
{
    private const string NenhumaOutraASucedeu = @"NOT EXISTS \(\s*SELECT 1\s*FROM selecao\.participantes_da_sessao AS (\w+)\s*WHERE \1\.participacao_anterior_id = \w+\.id\)";

    private readonly Contexto _contexto = new(new DbContextOptionsBuilder<Contexto>()
        .UseNpgsql("Host=modelo-sem-banco;Database=modelo").UseSnakeCaseNamingConvention().Options);

    [Fact(DisplayName = "As participações de todas as sessões da página vêm em uma consulta só, com a vigência decidida no banco")]
    public void Participacoes_VariasSessoes_UmaConsultaComAVigencia()
    {
        string sql = Reader().Participacoes([Guid.CreateVersion7(), Guid.CreateVersion7()]).ToQueryString();

        sql.Should().MatchRegex(NenhumaOutraASucedeu);
        sql.Should().Contain("sessao_id = ANY (").And.NotContain("selecao.inscricoes").And.NotContain("cpf").And.NotContain("nome");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SemSessao_ConvocacoesDaBanca_ExcluiQuemTemParticipacaoVigente(bool deUmaChamada)
    {
        PedidoDaAgenda pedido = new(Guid.CreateVersion7(), deUmaChamada ? Guid.CreateVersion7() : null,
            new(null, null, 20, PaginationDirection.Next, IncluirTotal: false));

        string sql = Reader().SemSessao(pedido).ToQueryString();

        sql.Should().MatchRegex(NenhumaOutraASucedeu).And.Contain("banca_id = @").And.NotContain("cpf").And.NotContain("nome");
        sql.Contains("chamada_id = @", StringComparison.Ordinal).Should().Be(deUmaChamada);
    }

    [Fact(DisplayName = "A consulta da própria pessoa não lê do banco a coluna do link da discussão")]
    public void DaInscricao_SessoesDaPessoa_NaoLeODaDiscussao()
    {
        string sql = Reader().DaInscricao(Guid.CreateVersion7()).ToQueryString();

        sql.Should().MatchRegex(NenhumaOutraASucedeu).And.Contain("link_da_entrevista").And.NotContain("discussao");
        sql.Should().Contain("inscricao_id = @").And.MatchRegex(@"ORDER BY \w+\.inicia_em, \w+\.id");
    }

    [Fact(DisplayName = "A presença das pessoas da página vem em uma consulta só, sem trazer a justificativa cifrada")]
    public void Presencas_VariasPessoas_UmaConsultaSemAJustificativa()
    {
        string sql = Reader().Presencas([Guid.CreateVersion7(), Guid.CreateVersion7()]).ToQueryString();

        sql.Should().Contain("participacao_id = ANY (").And.MatchRegex(@"numero_da_remarcacao = \w+\.numero_da_remarcacao");
        sql.Should().MatchRegex(@"justificativa_cifrada IS NOT NULL").And.NotMatchRegex(@"justificativa_cifrada\s*(,|\n)");
    }

    [Fact(DisplayName = "Para saber quem pode ser remarcado, a situação sai cifrada do banco")]
    public void Registros_SoTrazOQueDecideARemarcacao()
    {
        string sql = Reader().Registros([Guid.CreateVersion7()]).ToQueryString();

        sql.Should().Contain("= ANY (").And.Contain("selecao.votos_da_avaliacao").And.Contain("parecer_vigente_id IS NOT NULL");
        sql.Should().NotContain("motivo_id").And.Contain("situacao_cifrada").And.Contain("situacao_hmac");
    }

    public void Dispose() => _contexto.Dispose();

    private AgendaDasBancasReader Reader() => new(_contexto, ProtecaoDaAgendaDeTeste.Cifra, ProtecaoDaAgendaDeTeste.Indice);

    private sealed class Contexto(DbContextOptions<Contexto> options) : UniPlusDbContext(options)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
