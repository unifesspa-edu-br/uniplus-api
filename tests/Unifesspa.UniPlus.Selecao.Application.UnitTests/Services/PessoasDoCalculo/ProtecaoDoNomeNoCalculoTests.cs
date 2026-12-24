namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PessoasDoCalculo;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

/// <summary>
/// O nome pede a permissão da classe mais alta entre a de identificador e as que as versões do processo congelaram para ele, na lista e no
/// detalhe, seja qual for a versão que o cálculo leu.
/// </summary>
public sealed class ProtecaoDoNomeNoCalculoTests
{
    [Theory(DisplayName = "O nome sai com a permissão da classe que a versão congelou, e nunca abaixo da de identificador")]
    [InlineData("PUBLICO", true, false, true)]
    [InlineData("PESSOAL", false, true, false)]
    [InlineData("IDENTIFICADOR", true, false, true)]
    [InlineData("IDENTIFICADOR", false, true, false)]
    [InlineData("SENSIVEL", true, false, false)]
    [InlineData("SENSIVEL", false, true, true)]
    [InlineData("SENSIVEL", true, true, true)]
    public async Task Nome_PedeAPermissaoDaClasse(string classe, bool identificadores, bool sensiveis, bool sai)
    {
        CenarioDasPessoasDoCalculo cenario = new() { ClassesDoNome = [classe] };

        (await NomeSaiAsync(cenario, ConsultaDasPessoasDoCalculoTests.Conta(identificadores, sensiveis))).Should().Be((sai, sai));

        cenario.Inscricoes.ReceivedCalls().Should().HaveCount(sai ? 2 : 0, "o nome que não sai nem é lido");
    }

    [Theory(DisplayName = "Uma versão do processo que torna o nome sensível, anterior ou posterior às demais, passa a exigir a permissão de dados sensíveis")]
    [InlineData("IDENTIFICADOR", "SENSIVEL")]
    [InlineData("SENSIVEL", "IDENTIFICADOR")]
    public async Task Nome_SensivelEmOutraVersao(string primeira, string segunda)
    {
        CenarioDasPessoasDoCalculo cenario = new() { ClassesDoNome = [primeira, segunda] };

        (await NomeSaiAsync(cenario, ConsultaDasPessoasDoCalculoTests.Conta(identificadores: true))).Should().Be((false, false));
        (await NomeSaiAsync(cenario, ConsultaDasPessoasDoCalculoTests.Conta(sensiveis: true))).Should().Be((true, true));
    }

    [Theory(DisplayName = "Se uma versão do processo não pede o nome, falta a base legal nela, e ele não sai nem para quem tem as duas permissões")]
    [InlineData("IDENTIFICADOR", null)]
    [InlineData(null, "SENSIVEL")]
    public async Task Nome_UmaVersaoSemBaseLegal(string? primeira, string? segunda)
    {
        CenarioDasPessoasDoCalculo cenario = new() { ClassesDoNome = [primeira, segunda] };

        (await NomeSaiAsync(cenario, ConsultaDasPessoasDoCalculoTests.Conta(identificadores: true, sensiveis: true))).Should().Be((false, false));

        cenario.Inscricoes.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "O detalhe com o nome sensível registra uma vez a consulta de dados sensíveis, e não a de identificadores, que nada mostrou")]
    public async Task Obter_NomeSensivel_NaoRegistraIdentificadores()
    {
        CenarioDasPessoasDoCalculo cenario = new() { ClassesDoNome = ["SENSIVEL"] };
        DecisoesDeAcessoDeTeste conta = ConsultaDasPessoasDoCalculoTests.Conta(identificadores: true, sensiveis: true);

        await cenario.ObterAsync(conta, cenario.Ids[0]);

        await conta.RegistrouAsPermitidasAsync(PermissaoSelecao.ClassificacaoConsultar.Codigo, PermissaoSelecao.DadosSensiveisConsultar.Codigo);
    }

    [Fact(DisplayName = "Na lista, quem não vê o nome sensível tem o acesso registrado pela consulta da classificação, a única que mostrou algo")]
    public async Task Listar_NomeSensivelNaoMostrado_RegistraAConsulta()
    {
        CenarioDasPessoasDoCalculo cenario = new() { ClassesDoNome = ["SENSIVEL"] };
        DecisoesDeAcessoDeTeste conta = ConsultaDasPessoasDoCalculoTests.Conta(identificadores: true);

        await cenario.ListarAsync(conta);

        await conta.RegistrouCadaInscricaoComAsync(PermissaoSelecao.ClassificacaoConsultar.Codigo, cenario.Ids);
    }

    private static async Task<(bool NaLista, bool NoDetalhe)> NomeSaiAsync(CenarioDasPessoasDoCalculo cenario, DecisoesDeAcessoDeTeste conta)
    {
        JsonElement[] lista = [.. cenario.Resposta.Escrever((await cenario.ListarAsync(conta)).Value!.Itens).EnumerateArray()];
        JsonElement detalhe = cenario.Resposta.Escrever((await cenario.ObterAsync(conta, cenario.Ids[0])).Value!);
        bool[] naLista = [.. lista.Select(TemNome).Distinct()];
        return (naLista.Should().ContainSingle().Which, TemNome(detalhe));
    }

    private static bool TemNome(JsonElement pessoa) => pessoa.TryGetProperty("nome", out _);
}
