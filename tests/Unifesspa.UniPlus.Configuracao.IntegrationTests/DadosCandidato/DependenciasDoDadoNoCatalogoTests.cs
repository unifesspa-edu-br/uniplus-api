namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.DadosCandidato;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;

[Collection(ConfiguracaoDbCollection.Name)]
public sealed class DependenciasDoDadoNoCatalogoTests(ConfiguracaoDbFixture fixture)
{
    [Theory]
    [InlineData("MAIOR_IDADE_MEMBRO_FAMILIA", "IDADE_MEMBRO_FAMILIA")]
    [InlineData("IDADE_MEMBRO_FAMILIA", "DATA_NASCIMENTO_MEMBRO_FAMILIA")]
    public async Task Listar_DadoCalculado_DevolveDependenciaDireta(string codigo, string dependencia)
    {
        Dictionary<string, DadoCandidatoView> dados = await DadosDaSementeAsync();
        dados[codigo].Dependencias.Should().Equal(dependencia);
    }

    [Theory]
    [InlineData("DATA_NASCIMENTO_MEMBRO_FAMILIA")]
    [InlineData("COR_RACA")]
    public async Task Listar_DadoColetado_DevolveListaVazia(string codigo)
    {
        Dictionary<string, DadoCandidatoView> dados = await DadosDaSementeAsync();
        dados[codigo].Dependencias.Should().NotBeNull().And.BeEmpty();
    }

    [Fact]
    public async Task Listar_DadosDaSemente_DevolveAsDependenciasDoSistema()
    {
        Dictionary<string, DadoCandidatoView> dados = await DadosDaSementeAsync();
        dados.Keys.Should().Contain(DerivadosDoSistema.Dependencias.Keys);
        foreach (DadoCandidatoSeedItem item in DadoCandidatoSeed.Itens)
        {
            dados.Should().ContainKey(item.Codigo);
            dados[item.Codigo].Dependencias.Should().Equal(DerivadosDoSistema.Dependencias.GetValueOrDefault(item.Codigo) ?? []);
        }
    }

    [Fact]
    public async Task Listar_DadosCalculadosDeMembro_AlcancaOsDadosColetadosDaConferencia()
    {
        string[] codigos = DadoCandidatoSeed.Itens
            .Where(static item => item.Origem == OrigemDado.Calculado && item.Escopo == EscopoDado.MembroGrupo)
            .Select(static item => item.Codigo).ToArray();
        codigos.Should().NotBeEmpty().And.Contain("IDADE_MEMBRO_FAMILIA", "MAIOR_IDADE_MEMBRO_FAMILIA");
        Dictionary<string, DadoCandidatoView> dados = await DadosDaSementeAsync();
        foreach (string codigo in codigos)
        {
            DadosColetados(codigo, dados).Should().BeEquivalentTo(DerivadosDoSistema.DependenciasDoMembro(codigo));
        }
    }

    [Fact]
    public void DadosColetados_DependenciasComCiclo_LancaExcecaoComCodigoRepetido()
    {
        Dictionary<string, DadoCandidatoView> dados = new(StringComparer.Ordinal)
        {
            ["A"] = DadoDeTeste("A", ["B"]),
            ["B"] = DadoDeTeste("B", ["A"]),
        };
        Action consultar = () => DadosColetados("A", dados);
        consultar.Should().Throw<InvalidOperationException>().WithMessage("*A*");
    }

    private static DadoCandidatoView DadoDeTeste(string codigo, IReadOnlyList<string> dependencias) =>
        new(Guid.Empty, codigo, codigo, codigo, default!, default!, default!, null, "", "", null, null,
            true, default!, default!, "", true)
        { Dependencias = dependencias };

    private async Task<Dictionary<string, DadoCandidatoView>> DadosDaSementeAsync()
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext(userId: null);
        IReadOnlyList<DadoCandidatoView> dados = await new DadoCandidatoReader(contexto).ListarAsync();
        return dados.Where(static dado => DadoCandidatoSeed.Itens.Any(item => item.Codigo == dado.Codigo))
            .ToDictionary(static dado => dado.Codigo, StringComparer.Ordinal);
    }

    private static string[] DadosColetados(string codigo, IReadOnlyDictionary<string, DadoCandidatoView> dados) =>
        DadosColetados(codigo, dados, new HashSet<string>(StringComparer.Ordinal));

    private static string[] DadosColetados(
        string codigo, IReadOnlyDictionary<string, DadoCandidatoView> dados, HashSet<string> caminho)
    {
        if (!caminho.Add(codigo))
        {
            throw new InvalidOperationException($"Ciclo de dependências detectado no dado '{codigo}'.");
        }
        string[] resultado = dados[codigo].Dependencias.Count == 0
            ? [codigo]
            : dados[codigo].Dependencias.SelectMany(dependencia => DadosColetados(dependencia, dados, caminho))
                .Distinct(StringComparer.Ordinal).ToArray();
        caminho.Remove(codigo);
        return resultado;
    }
}
