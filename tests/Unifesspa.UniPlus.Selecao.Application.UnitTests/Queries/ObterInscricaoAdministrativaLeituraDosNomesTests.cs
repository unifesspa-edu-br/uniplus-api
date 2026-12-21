namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.ConsultaAdministrativaDeTeste;

public sealed class ObterInscricaoAdministrativaLeituraDosNomesTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task NomesIdentificadores_Permissoes_DeterminamOmissao(bool consultar, bool revelar)
    {
        InscricaoAdministrativaDeTeste cenario = ComNomes("IDENTIFICADOR");
        InscricaoAdministrativaDeTeste.Mundo mundo = cenario.Montar();
        DecisoesDeAcessoDeTeste pessoa = new("operador", Permissoes(consultar, revelar));
        await Executar(mundo, pessoa, cenario.ProcessoId, cenario.InscricaoId);
        await mundo.Leitura.Received(1).ObterComEnviosAsync(cenario.InscricaoId,
            Arg.Is<IReadOnlyCollection<string>>(codigos => consultar ? codigos.Count == 0 : codigos.Contains("NOME") && codigos.Contains("NOME_SOCIAL") && codigos.Count == 2), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VersaoSemNomes_OmiteAmbosOsCodigos()
    {
        InscricaoAdministrativaDeTeste cenario = new(PersonasDeTeste.FernandaDrumond);
        InscricaoAdministrativaDeTeste.Mundo mundo = cenario.Montar();
        await Executar(mundo, new DecisoesDeAcessoDeTeste("operador", PermissaoSelecao.InscricoesConsultar), cenario.ProcessoId, cenario.InscricaoId);
        await mundo.Leitura.Received(1).ObterComEnviosAsync(cenario.InscricaoId, Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.Count == 2 && codigos.Contains("NOME") && codigos.Contains("NOME_SOCIAL")), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NomesPessoais_DecisaoPessoal_DeterminaOmissao(bool consultar)
    {
        InscricaoAdministrativaDeTeste cenario = ComNomes("PESSOAL");
        InscricaoAdministrativaDeTeste.Mundo mundo = cenario.Montar();
        PermissaoSelecao[] permissoes = consultar ? [PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPessoaisConsultar] : [PermissaoSelecao.InscricoesConsultar];
        await Executar(mundo, new DecisoesDeAcessoDeTeste("operador", permissoes), cenario.ProcessoId, cenario.InscricaoId);
        await mundo.Leitura.Received(1).ObterComEnviosAsync(cenario.InscricaoId,
            Arg.Is<IReadOnlyCollection<string>>(codigos => consultar ? codigos.Count == 0 : codigos.Contains("NOME") && codigos.Contains("NOME_SOCIAL") && codigos.Count == 2), Arg.Any<CancellationToken>());
    }

    private static InscricaoAdministrativaDeTeste ComNomes(string classificacao) =>
        new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond)
            .Dado("NOME", classificacao, TipoDeCampo.Texto, Texto("Pessoa fictícia"))
            .Dado("NOME_SOCIAL", classificacao, TipoDeCampo.Texto, Texto("Nome fictício"));
}
