namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas.CenarioDoCadastroDasBancas;

/// <summary>As regras do edital que a lista mostra em cada banca, do edital ou cadastrada pela unidade.</summary>
public sealed class RegrasDaBancaNaListaTests
{
    private static readonly string[] Modalidades = ["LI_EP"];

    private readonly CenarioDoCadastroDasBancas _cenario;
    private ConfiguracaoComBancasDeTeste _declaradas = null!;

    public RegrasDaBancaNaListaTests() => _cenario = new(bancasAMais: Declarar);

    [Fact(DisplayName = "A banca da fase traz o que o edital declara, e a cadastrada ao lado dela traz o mesmo")]
    public async Task BancaDaFase_CadastradaRepeteAOrigem()
    {
        Guid declarada = _cenario.DaFase("declarada");

        Guid cadastrada = (await _cenario.Cadastrar(declarada, Validos)).Value!.BancaId;

        await ConferirRegrasAsync(declarada, encerraNaPrimeira: true, declarada, cadastrada);
    }

    [Fact(DisplayName = "A banca da etapa traz o que o edital declara, e a cadastrada ao lado dela traz o mesmo")]
    public async Task BancaDaEtapa_CadastradaRepeteAOrigem()
    {
        Guid declarada = _declaradas.DaEtapa("entrevista");

        Guid cadastrada = (await _cenario.Cadastrar(declarada, Validos, etapa: _declaradas.EtapaDa("entrevista"))).Value!.BancaId;

        await ConferirRegrasAsync(declarada, encerraNaPrimeira: false, declarada, cadastrada);
    }

    [Fact(DisplayName = "A banca cujo edital não declara as regras vem com elas nulas")]
    public async Task BancaSemDeclaracao_Nulas()
    {
        BancaDaAnaliseDto banca = (await BancasDaAnaliseAsync(_cenario.Documental))[0];

        (banca.RegraDeDeliberacao, banca.ConsequenciaDaAusencia, banca.ImpedeQuemAvaliouDeJulgarORecurso, banca.EncerraRecursoNaPrimeiraInstancia)
            .Should().Be((null, null, null, false));
    }

    private void Declarar(ConfiguracaoComBancasDeTeste bancas) => _declaradas = bancas
        .DeclarandoNasProximasBancas(BancasDeTeste.Regra(), ConsequenciaDoDescumprimento.EliminaDoProcesso, impedeQuemAvaliou: true)
        .ComBancaNaFase("declarada", TiposDeBancaCopiadosDeTeste.Com(
            TipoDeBanca.AnaliseDocumental, PapelDaBanca.AvaliaOMerito, encerraRecursoNaPrimeiraInstancia: true), Modalidades)
        .ComEtapa(2, TipoDeBanca.Entrevista, Modalidades, ["entrevista"]);

    private async Task ConferirRegrasAsync(Guid analise, bool encerraNaPrimeira, params Guid[] bancas)
    {
        IReadOnlyList<BancaDaAnaliseDto> lidas = await BancasDaAnaliseAsync(analise);
        RegraDeDeliberacaoDto? regra = ProjecaoDaRegraDeDeliberacao.De(BancasDeTeste.Regra());

        lidas.Select(static banca => banca.BancaId).Should().Equal(bancas);
        lidas.Should().OnlyContain(banca => banca.RegraDeDeliberacao == regra
            && banca.ConsequenciaDaAusencia!.Codigo == ConsequenciaDoDescumprimento.EliminaDoProcesso.Codigo()
            && banca.ImpedeQuemAvaliouDeJulgarORecurso == true
            && banca.EncerraRecursoNaPrimeiraInstancia == encerraNaPrimeira);
    }

    private async Task<IReadOnlyList<BancaDaAnaliseDto>> BancasDaAnaliseAsync(Guid declarada) =>
        (await _cenario.Processo.Listar()).Value!.Analises.Single(analise => analise.BancaDeclaradaId == declarada).Bancas;
}
