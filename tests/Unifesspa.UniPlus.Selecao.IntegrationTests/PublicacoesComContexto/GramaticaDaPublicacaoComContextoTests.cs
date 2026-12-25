namespace Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class GramaticaDaPublicacaoComContextoTests(BancoDasPublicacoesComContexto banco) : IClassFixture<BancoDasPublicacoesComContexto>
{
    [Theory]
    [InlineData("fase", "PRELIMINAR")]
    [InlineData("etapa", "PRELIMINAR")]
    [InlineData("fase", "DEFINITIVO")]
    [InlineData("etapa", "DEFINITIVO")]
    [InlineData("fase", "-")]
    [InlineData("etapa", "-")]
    public async Task ChaveDoItem_ComLugarETipoValidosEPapelOuSemPapel_EAceita(string lugar, string papel)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        await cenario.PrepararAsync(conexao);
        Guid ato = Guid.NewGuid();
        string chave = $"{lugar}:{Guid.NewGuid()}|RESULTADO|{papel}";
        IdentidadeDoItemDoEdital.LugarGravadoNaChave(chave).Should().NotBeNull();
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(ato) + cenario.InserirPublicacao(ato).Replace(cenario.Item, chave, StringComparison.Ordinal));
        (await cenario.ContarAsync(conexao, "publicacoes_com_contexto")).Should().Be(1);
    }

    [Theory]
    [InlineData("outro:01234567-89ab-cdef-0123-456789abcdef|RESULTADO|PRELIMINAR", false)]
    [InlineData("01234567-89ab-cdef-0123-456789abcdef|RESULTADO|PRELIMINAR", false)]
    [InlineData("fase:01234567-89AB-CDEF-0123-456789ABCDEF|RESULTADO|PRELIMINAR", false)]
    [InlineData("fase:0123|RESULTADO|PRELIMINAR", false)]
    [InlineData("fase:01234567-89ab-cdef-0123-456789abcdeg|RESULTADO|PRELIMINAR", false)]
    [InlineData("fase:01234567-89ab-cdef-0123-456789abcdef|RESULTADO", true)]
    [InlineData("fase:01234567-89ab-cdef-0123-456789abcdef|RESULTADO|PRELIMINAR|outro", true)]
    [InlineData("fase:01234567-89ab-cdef-0123-456789abcdef||PRELIMINAR", true)]
    [InlineData("fase:01234567-89ab-cdef-0123-456789abcdef|RESULTADO|OUTRO", true)]
    [InlineData(" fase:01234567-89ab-cdef-0123-456789abcdef|RESULTADO|PRELIMINAR", false)]
    [InlineData("fase:01234567-89ab-cdef-0123-456789abcdef|RESULTADO|", true)]
    public async Task ChaveDoItem_Malformada_ERecusada(string chave, bool lugarValido)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDasPublicacoesComContexto cenario = new();
        await cenario.PrepararAsync(conexao);
        Guid ato = Guid.NewGuid();
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(ato));
        (IdentidadeDoItemDoEdital.LugarGravadoNaChave(chave) is not null).Should().Be(lugarValido);
        Func<Task> executar = () => CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirPublicacao(ato).Replace(cenario.Item, chave, StringComparison.Ordinal));
        PostgresException erro = (await executar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be("23514");
        erro.ConstraintName.Should().Be("ck_publicacoes_com_contexto_chave_do_item");
        (await cenario.ContarAsync(conexao, "atos_do_processo")).Should().Be(1);
        (await cenario.ContarAsync(conexao, "publicacoes_com_contexto")).Should().Be(0);
        (await cenario.ContarAsync(conexao, "preliminares_do_definitivo")).Should().Be(0);
    }
}
