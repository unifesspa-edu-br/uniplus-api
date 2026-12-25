namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O aviso de que falta a segunda banca do tipo e o local que o edital declara para a banca.</summary>
public sealed class BancaUnicaELocalDoEditalTests
{
    private const string LocalNoEdital = "Sala 1";

    private static readonly string[] Modalidades = ["LI_PPI", "LI_EP"];
    private static readonly string[] OutrasModalidades = ["LB_PPI"];
    private static readonly PessoaDaBanca Autora = new("emissor", "conta");

    private static readonly TipoDeBancaCopiado PedeDuas =
        TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Heteroidentificacao, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: true);

    [Fact(DisplayName = "Falta a segunda banca enquanto só uma do tipo está aberta, contando a cadastrada e sem contar a encerrada")]
    public async Task FaltaSegundaBanca_ContaAsAbertasDoEditalEAsCadastradas()
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste().ComBancaNaFase("hetero", PedeDuas, Modalidades);
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);

        (await FaltasAsync(cenario)).Should().Equal(true);
        CadastroDaBanca cadastrada = Cadastrar(cenario, bancas.DaFase("hetero"));
        (await FaltasAsync(cenario)).Should().Equal(false);
        cadastrada.Encerrar(Autora, CenarioDaFormaDeEncaminhamento.Agora).IsSuccess.Should().BeTrue();
        (await FaltasAsync(cenario)).Should().Equal(true);
    }

    [Fact(DisplayName = "Duas bancas do tipo na fase bastam, mesmo com modalidades diferentes; a da etapa e a de outro tipo não contam")]
    public async Task FaltaSegundaBanca_ContaPorLugarETipo()
    {
        ConfiguracaoComBancasDeTeste comUma = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, Modalidades)
            .ComBancaNaFase("hetero", PedeDuas, Modalidades)
            .ComEtapa(1, TipoDeBanca.Heteroidentificacao, Modalidades, ["da_etapa"]);

        (await FaltasAsync(new(comUma))).Should().Equal(false, true, false);
        (await FaltasAsync(new(comUma.ComBancaNaFase("outra_hetero", PedeDuas, OutrasModalidades)))).Should().Equal(false, false, false, false);
    }

    [Fact(DisplayName = "A banca única de tipo que não pede duas não gera o aviso")]
    public async Task FaltaSegundaBanca_TipoSemAMarca_Falso() =>
        (await FaltasAsync(new(new ConfiguracaoComBancasDeTeste().ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, Modalidades))))
            .Should().Equal(false);

    [Fact(DisplayName = "O local do edital e o do cadastro vêm separados, e a banca cadastrada repete o local do edital da origem")]
    public async Task Locais_VemSeparados()
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("hetero", TipoDeBanca.Heteroidentificacao, Modalidades)
            .ComSessao("hetero");
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        Cadastrar(cenario, bancas.DaFase("hetero"));
        Cadastrar(cenario, bancas.DaFase("hetero"), local: "Bloco 2");

        (await BancasAsync(cenario)).Select(static banca => (banca.Local, banca.LocalDoEdital))
            .Should().Equal((null, LocalNoEdital), (null, LocalNoEdital), ("Bloco 2", LocalNoEdital));
    }

    [Fact(DisplayName = "Sem sessão no edital, o local do edital vem nulo e não repete o do cadastro")]
    public async Task LocalDoEdital_SemSessao_Nulo()
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste().ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, Modalidades);
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        Cadastrar(cenario, bancas.DaFase("documental"), local: "Bloco 2");

        (await BancasAsync(cenario)).Select(static banca => (banca.Local, banca.LocalDoEdital)).Should().Equal((null, null), ("Bloco 2", null));
    }

    private static async Task<IEnumerable<bool>> FaltasAsync(CenarioDaFormaDeEncaminhamento cenario) =>
        (await cenario.Listar()).Value!.Analises.Select(static analise => analise.FaltaSegundaBanca);

    private static async Task<IReadOnlyList<BancaDaAnaliseDto>> BancasAsync(CenarioDaFormaDeEncaminhamento cenario) =>
        (await cenario.Listar()).Value!.Analises.Should().ContainSingle().Which.Bancas;

    private static CadastroDaBanca Cadastrar(CenarioDaFormaDeEncaminhamento cenario, Guid origem, string? local = null)
    {
        IdentidadeDaBanca banca = IdentidadeDaBanca.CadastrarAoLadoDe(cenario.Cadastros.Bancas.Single(item => item.Id == origem));
        CadastroDaBanca cadastro = CadastroDaBanca.Cadastrar(
            banca, new("Banca da tarde", local, []), Autora, CenarioDaFormaDeEncaminhamento.Agora).Value!;
        cenario.Cadastros.Adicionar(banca, cadastro);
        return cadastro;
    }
}
