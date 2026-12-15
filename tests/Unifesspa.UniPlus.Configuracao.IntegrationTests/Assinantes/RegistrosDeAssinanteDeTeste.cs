namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

using Npgsql;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Records;

/// <summary>Registros do cadastro de assinantes para os testes, com bytes sem relação com pessoa real.</summary>
internal static class RegistrosDeAssinanteDeTeste
{
    public const short Ativa = 1;
    public const short Inativa = 2;

    public static CadastroDeAssinanteRecord Novo(byte cpfIndice = 1, short situacao = Ativa) =>
        new(Guid.CreateVersion7())
        {
            Nome = "Pessoa de Teste",
            CpfCifrado = [cpfIndice, 10],
            CpfIndiceCego = [cpfIndice],
            EmailCifrado = [cpfIndice, 20],
            TelefoneCifrado = [cpfIndice, 30],
            UnidadeId = Guid.CreateVersion7(),
            Situacao = situacao,
            ReferenciaDoConvite = Guid.NewGuid(),
            RevisaoDoAceite = 1,
            RevisaoConfirmada = 0,
            VersaoDoCadastro = 1,
        };

    public static CadastroDeAssinanteRecord ComAceite(byte cpfIndice, string emissor, string codigo, DateTimeOffset instante)
    {
        CadastroDeAssinanteRecord registro = Novo(cpfIndice);
        registro.ContaEmissor = emissor;
        registro.ContaCodigo = codigo;
        registro.RevisaoConfirmada = registro.RevisaoDoAceite;
        registro.PrimeiroAceiteEm = instante;
        registro.UltimoAceiteEm = instante;
        return registro;
    }

    public static async Task ApagarTudoAsync(string cadeiaDeConexao)
    {
        await using NpgsqlConnection conexao = new(cadeiaDeConexao);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("DELETE FROM configuracao.cadastros_de_assinantes", conexao);
        await comando.ExecuteNonQueryAsync();
    }
}
