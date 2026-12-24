namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AnalisesSemBancaDosConvocadosTests
{
    private const string Ampla = "AC";
    private const string Ppi = "LB_PPI";
    private readonly CenarioDoEncaminhamento _cenario = new();

    [Fact(DisplayName = "Com todas as bancas prontas não há análise sem banca")]
    public async Task Apurar_TodasProntas_NadaAAvisar()
    {
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, _cenario.Banca("documental", TipoDeBanca.AnaliseDocumental, Ampla, Ppi)));

        Conferir(await _cenario.SemBancaAsync(Ampla, Ppi), [], []);
    }

    [Fact(DisplayName = "A análise em que nenhuma banca atende uma das modalidades não tem banca prevista")]
    public async Task Apurar_NenhumaBancaAtende_SemBancaPrevista()
    {
        BancaDaEtapa banca = _cenario.Banca("documental", TipoDeBanca.AnaliseDocumental, Ampla);
        EtapaProcesso etapa = CenarioDoEncaminhamento.Etapa(1, banca);
        _cenario.ComEtapas(etapa);

        Conferir(await _cenario.SemBancaAsync(Ampla, Ppi), [new(etapa.Id, banca.Tipo.Nome)], []);
    }

    [Fact(DisplayName = "A análise em que nenhuma das bancas está completa aparece uma vez só, mesmo atendendo várias modalidades")]
    public async Task Apurar_NenhumaPronta_SemBancaPronta()
    {
        BancaDaEtapa primeira = _cenario.Banca("primeira", TipoDeBanca.AnaliseDocumental, Ampla, Ppi);
        BancaDaEtapa segunda = _cenario.Banca("segunda", TipoDeBanca.AnaliseDocumental, Ampla, Ppi);
        EtapaProcesso etapa = CenarioDoEncaminhamento.Etapa(1, primeira, segunda);
        _cenario.ComEtapas(etapa).SemComposicao(primeira, segunda);

        Conferir(await _cenario.SemBancaAsync(Ampla, Ppi), [], [new(etapa.Id, primeira.Tipo.Nome)]);
    }

    [Fact(DisplayName = "Uma banca pronta entre as que fazem a mesma análise basta")]
    public async Task Apurar_UmaDeDuasPronta_NadaAAvisar()
    {
        BancaDaEtapa primeira = _cenario.Banca("primeira", TipoDeBanca.AnaliseDocumental, Ampla);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, primeira, _cenario.Banca("segunda", TipoDeBanca.AnaliseDocumental, Ampla)));
        _cenario.SemComposicao(primeira);

        Conferir(await _cenario.SemBancaAsync(Ampla), [], []);
    }

    [Fact(DisplayName = "A etapa cujo público exclui a modalidade não conta para ela")]
    public async Task Apurar_ModalidadeForaDoPublico_NaoConta()
    {
        _cenario.ComEtapas(CenarioDoEncaminhamento.EtapaDe(
            1, BancasDaChamadaDeTeste.Convocado(Ppi), _cenario.Banca("hetero", TipoDeBanca.Heteroidentificacao, Ppi)));

        Conferir(await _cenario.SemBancaAsync(Ampla), [], []);
    }

    [Fact(DisplayName = "A etapa cujo público depende de resposta conta, e nenhuma inscrição é lida")]
    public async Task Apurar_PublicoDependeDeResposta_ContaSemLerInscricao()
    {
        BancaDaEtapa banca = _cenario.Banca("biopsicossocial", TipoDeBanca.Heteroidentificacao, Ampla);
        EtapaProcesso etapa = CenarioDoEncaminhamento.EtapaDe(
            1, ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.Deficiencia, Operador.Igual, "FISICA"), banca);
        _cenario.ComEtapas(etapa).SemComposicao(banca);

        Conferir(await _cenario.SemBancaAsync(Ampla), [], [new(etapa.Id, banca.Tipo.Nome)]);
        _cenario.LeuInscricoes.Should().BeFalse();
    }

    [Fact(DisplayName = "Sem a fase na versão, nada se apura")]
    public async Task Apurar_FaseForaDaVersao_Nula()
    {
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, _cenario.Banca("documental", TipoDeBanca.AnaliseDocumental, Ampla)));

        (await _cenario.SemBancaNaFaseAsync(Guid.CreateVersion7(), Ampla)).Should().BeNull();
    }

    private static void Conferir(AnalisesSemBanca? apuradas, AnaliseSemBanca[] semPrevista, AnaliseSemBanca[] semPronta)
    {
        apuradas!.SemBancaPrevista.Should().Equal(semPrevista);
        apuradas.SemBancaPronta.Should().Equal(semPronta);
    }
}
