namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas.CenarioDoCadastroDasBancas;

/// <summary>
/// A mudança dos períodos de uma banca cuja pessoa também atua em outra paralela a ela. A outra banca trabalha por quatro horas, no
/// período que o cenário dá às bancas cadastradas.
/// </summary>
public sealed class HorariosDosIntegrantesAoAlterarTests
{
    private const string Coincidente = $"periodosDeTrabalho: {CadastroDaBancaErrorCodes.IntegranteComHorarioCoincidente}";

    private readonly CenarioDoCadastroDasBancas _cenario = new();

    [Fact(DisplayName = "A recusa dos horários sai junto com as dos dados, depois delas, e some quando os períodos deixam de coincidir")]
    public async Task Alterar_CorrigindoUmaRecusaPorVez_SegueAOrdem()
    {
        await ComAMesmaPessoaNaOutraBancaAsync();
        DadosDoCadastroDaBanca coincidentes = new(null, new('l', 301), [Periodo(null), Periodo(1)]);

        (await TentarAsync(coincidentes)).Should().Equal([.. RecusasDosInvalidos, Coincidente]);
        (await TentarAsync(Validos)).Should().Equal(Coincidente);
        (await TentarAsync(Validos with { PeriodosDeTrabalho = null })).Should().BeEmpty("a banca já estava sem períodos, e eles não mudaram");
        (await TentarAsync(Validos with { PeriodosDeTrabalho = [Depois(4)] })).Should().BeEmpty();
    }

    [Fact(DisplayName = "Todas as bancas paralelas são bloqueadas de uma vez, antes de ler o cadastro, quem atua e os horários")]
    public async Task Alterar_BloqueiaAsParalelasAntesDeLer()
    {
        Guid cadastrada = await ComAMesmaPessoaNaOutraBancaAsync();
        _cenario.Processo.Roteiro.Clear();

        (await TentarAsync(Validos with { PeriodosDeTrabalho = [Depois(4)] })).Should().BeEmpty();

        _cenario.Processo.Roteiro.Should().Equal("trava o processo", "lê a versão vigente", "lê a última versão", "trava as bancas paralelas",
            "lê o cadastro", "lê quem atua na banca", "lê a última versão", "lê o que fazem nas outras", "lê os horários", "inclui o cadastro",
            "salva");
        _cenario.Travadas.Should().BeEquivalentTo([_cenario.Documental, _cenario.SegundaDocumental, cadastrada]);
    }

    [Fact(DisplayName = "A banca paralela que faz outra análise, por ter outro papel, também é bloqueada ao mudar os horários")]
    public async Task Alterar_ParalelaDeOutraAnalise_TambemEBloqueada()
    {
        CenarioDoCadastroDasBancas cenario = new(bancasAMais: static bancas => bancas
            .ComBancaNaFase("entrevista", TipoDeBanca.Entrevista, ["LI_PPI"])
            .ComBancaNaFase("entrevista_que_importa",
                TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Entrevista, PapelDaBanca.ImportaCandidatos), ["LI_PPI"]));
        (Guid entrevista, Guid queImporta) = (cenario.DaFase("entrevista"), cenario.DaFase("entrevista_que_importa"));
        (await cenario.Processo.Listar()).Value!.Analises.Select(static analise => analise.BancaDeclaradaId)
            .Should().Contain([entrevista, queImporta], "cada uma identifica a sua análise");

        (await cenario.Alterar(entrevista, Validos, Lida("\"0\""))).IsSuccess.Should().BeTrue();

        cenario.Travadas.Should().BeEquivalentTo([entrevista, queImporta]);
    }

    [Fact(DisplayName = "A banca cadastrada enquanto se esperava o bloqueio também é conferida")]
    public async Task Alterar_BancaCadastradaDuranteAEspera_Confere()
    {
        _cenario.DuranteAEspera = async () => await ComAMesmaPessoaNaOutraBancaAsync();

        (await TentarAsync(Validos)).Should().Equal(Coincidente);
    }

    [Fact(DisplayName = "A pessoa que atua em banca que não é paralela não impede a mudança")]
    public async Task Alterar_PessoaEmBancaNaoParalela_Aceita()
    {
        _cenario.Atuacoes.PorAMesmaPessoa(CenarioDaFormaDeEncaminhamento.Agora, _cenario.SegundaDocumental, _cenario.ImportacaoDoInep, _cenario.Hetero);

        (await TentarAsync(Validos)).Should().BeEmpty();
        _cenario.Processo.Roteiro.Should().NotContain("lê os horários");
    }

    private Task<string[]> TentarAsync(DadosDoCadastroDaBanca dados) =>
        RecusasAsync(_cenario.Alterar(_cenario.SegundaDocumental, dados, Lida(_cenario.RevisaoDa(_cenario.SegundaDocumental).ETag)));

    private async Task<Guid> ComAMesmaPessoaNaOutraBancaAsync()
    {
        Guid outra = await _cenario.CadastradaAsync();
        _cenario.Atuacoes.PorAMesmaPessoa(CenarioDaFormaDeEncaminhamento.Agora, _cenario.SegundaDocumental, outra);
        return outra;
    }

    private static PeriodoDeTrabalhoInformado Depois(int horas) =>
        Periodo(1) with { IniciaEm = Periodo(1).IniciaEm!.Value.AddHours(horas), TerminaEm = Periodo(1).TerminaEm!.Value.AddHours(horas) };
}
