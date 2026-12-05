namespace Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;

using AwesomeAssertions;

public sealed class ClassificadorDeLeiturasTests
{
    private static readonly string[] Tabelas =
    [
        "pedidos_de_concessao", "anexos_do_pedido", "trocas_de_versao_do_pedido",
        "decisoes_do_pedido", "aceites_do_termo",
    ];

    [Fact]
    public void Observa_VerificacaoDeAcessoComAceiteDaPessoa_NaoObservaPedido()
    {
        const string sql = """
            SELECT (SELECT i0.impressao FROM autorizacao.implantacoes_das_permissoes AS i0),
              s4."PerfilNome" IS NOT NULL,
              NOT EXISTS (SELECT 1 FROM autorizacao.termos_de_responsabilidade AS t
                WHERE NOT EXISTS (SELECT 1 FROM autorizacao.aceites_do_termo AS a
                  WHERE a.pessoa_emissor = @emissor AND a.pessoa_conta_id = @conta AND a.numero >= t.numero))
            """;

        ClassificadorDeLeituras.Observa(sql, Tabelas).Should().BeFalse();
    }

    [Fact]
    public void Observa_CargaDoPedido_ObservaEReprovaComoExistencia()
    {
        const string sql = "SELECT t.id, t.desfecho FROM autorizacao.pedidos_de_concessao AS t WHERE t.id = @id";

        ClassificadorDeLeituras.Observa(sql, Tabelas).Should().BeTrue();
        ClassificadorDeLeituras.ConsultaDeExistencia(sql).Should().BeFalse();
    }

    [Theory]
    [InlineData("SELECT EXISTS (SELECT 1 FROM autorizacao.pedidos_de_concessao AS p WHERE p.id = @id)", true)]
    [InlineData("SELECT 1 FROM autorizacao.pedidos_de_concessao AS p WHERE p.id = @id LIMIT 1", true)]
    [InlineData("SELECT EXISTS (SELECT 1 FROM autorizacao.pedidos_de_concessao AS p)", false)]
    [InlineData("SELECT EXISTS (SELECT 1 FROM autorizacao.pedidos_de_concessao AS p WHERE p.desfecho = @valor)", false)]
    [InlineData("SELECT EXISTS (SELECT 1 FROM autorizacao.pedidos_de_concessao AS p WHERE x.id = @id)", false)]
    [InlineData("SELECT EXISTS (SELECT 1 FROM autorizacao.pedidos_de_concessao AS p WHERE p.id = @id AND p.desfecho = @valor)", false)]
    [InlineData("SELECT EXISTS (SELECT 1 FROM autorizacao.pedidos_de_concessao AS p WHERE p.id = @id OR p.id = @outro)", false)]
    [InlineData("SELECT EXISTS (SELECT 1 FROM autorizacao.pedidos_de_concessao AS p WHERE p.id = @)", false)]
    [InlineData("SELECT EXISTS (SELECT 1 FROM autorizacao.anexos_do_pedido AS p WHERE p.id = @id)", false)]
    [InlineData("SELECT EXISTS (SELECT 1 FROM autorizacao.pedidos_de_concessao p WHERE p.id = @id)", true)]
    [InlineData("SELECT p.id FROM autorizacao.pedidos_de_concessao AS p WHERE p.id = @id LIMIT 1", false)]
    [InlineData("SELECT EXISTS (SELECT p.id FROM autorizacao.pedidos_de_concessao AS p WHERE p.id = @id)", false)]
    [InlineData("SELECT 1 FROM autorizacao.pedidos_de_concessao AS p WHERE p.id = @id ORDER BY p.id LIMIT 1", false)]
    [InlineData("SELECT EXISTS (SELECT 1 FROM autorizacao.pedidos_de_concessao AS p WHERE p.id = @id), p.id", false)]
    public void ConsultaDeExistencia_FormasDeConsulta_ClassificaProjecao(string sql, bool esperada)
    {
        ClassificadorDeLeituras.ConsultaDeExistencia(sql).Should().Be(esperada);
    }

    [Theory]
    [InlineData("SELECT a.pedido_id FROM autorizacao.aceites_do_termo AS a", true)]
    [InlineData("SELECT 1 FROM autorizacao.aceites_do_termo a WHERE a.pedido_id=@id LIMIT 1", true)]
    [InlineData("SELECT a.numero FROM autorizacao.aceites_do_termo a WHERE a.pessoa_conta_id=@id", false)]
    [InlineData("SELECT x.pedido_id FROM autorizacao.aceites_do_termo a JOIN outra x ON x.id=a.numero", false)]
    [InlineData("SELECT a.id FROM autorizacao.anexos_do_pedido a", true)]
    [InlineData("SELECT t.id FROM autorizacao.trocas_de_versao_do_pedido t", true)]
    [InlineData("SELECT d.id FROM autorizacao.decisoes_do_pedido d", true)]
    public void Observa_TabelasEColunas_ClassificaLeitura(string sql, bool esperada)
    {
        ClassificadorDeLeituras.Observa(sql, Tabelas).Should().Be(esperada);
    }
}
