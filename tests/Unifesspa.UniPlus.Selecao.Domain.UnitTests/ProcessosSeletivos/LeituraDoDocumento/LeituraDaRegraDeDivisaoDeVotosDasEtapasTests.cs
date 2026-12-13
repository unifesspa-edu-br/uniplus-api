namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

/// <summary>A regra de divisão de votos da etapa entra como declarada; o código desconhecido cita valor e etapa, acumula com as demais recusas na ordem da leitura e deixa a regra de fora.</summary>
public sealed class LeituraDaRegraDeDivisaoDeVotosDasEtapasTests
{
    private const string Codigo = "RESULTADO_FAVORAVEL_A_PESSOA_CANDIDATA";

    [Fact(DisplayName = "A etapa com o código oficial entra com a regra")]
    public void Etapa_Valida_EntraComARegra()
    {
        EtapasLidas lidas = Ler(Etapa(0, "etapa_a") with { RegraDeDivisaoDeVotos = Codigo });

        lidas.Etapas.Single().RegraDeDivisaoDeVotos.Should().Be(RegraDeDivisaoDeVotos.ResultadoFavoravelAPessoaCandidata);
        PartesRecusadas(lidas).Should().BeEmpty();
    }

    [Fact(DisplayName = "A etapa sem a regra entra sem regra e sem recusa")]
    public void Etapa_Ausente_EntraSemRegra()
    {
        EtapasLidas lidas = Ler(Etapa(0, "etapa_a"));

        lidas.Etapas.Single().RegraDeDivisaoDeVotos.Should().BeNull();
        PartesRecusadas(lidas).Should().BeEmpty();
    }

    [Fact(DisplayName = "O código desconhecido é recusado no campo da etapa, citando o valor e a etapa")]
    public void Etapa_Desconhecida_RecusaCitandoValorEEtapa()
    {
        EtapasLidas lidas = Ler(Etapa(0, "etapa_a") with { RegraDeDivisaoDeVotos = "OUTRA_REGRA" });

        lidas.Etapas.Single().RegraDeDivisaoDeVotos.Should().BeNull();
        PartesRecusadas(lidas).Should().Equal(("/etapas/0/regraDeDivisaoDeVotos", ProcessoSeletivoErrorCodes.RegraDeDivisaoDeVotosInvalida));
        Mensagens(lidas).Single().Should().Contain("\"OUTRA_REGRA\"").And.Contain("\"Prova objetiva de exemplo\"");
    }

    [Fact(DisplayName = "A recusa da regra acumula com a recusa independente da banca, na ordem da leitura")]
    public void Etapa_DesconhecidaEBancaInvalida_AcumulaNaOrdemDaLeitura()
    {
        BancaNoDocumento banca = BancaDaEtapa(0, "banca_0") with { LimiteDeCadastrosPorAvaliador = 0m };

        EtapasLidas lidas = Ler(Etapa(0, "etapa_a").ComBancas(banca) with { RegraDeDivisaoDeVotos = "OUTRA_REGRA" });

        PartesRecusadas(lidas).Should().Equal(
            ("/etapas/0/regraDeDivisaoDeVotos", ProcessoSeletivoErrorCodes.RegraDeDivisaoDeVotosInvalida),
            ("/etapas/0/bancas/0/limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido));
    }

    [Fact(DisplayName = "A recusa de uma etapa não impede a leitura da regra da outra")]
    public void DuasEtapas_UmaDesconhecida_AOutraConserva()
    {
        EtapasLidas lidas = Ler(
            Etapa(0, "etapa_a") with { RegraDeDivisaoDeVotos = "OUTRA_REGRA" },
            Etapa(1, "etapa_b") with { RegraDeDivisaoDeVotos = Codigo });

        lidas.Etapas.Select(etapa => etapa.RegraDeDivisaoDeVotos).Should().Equal(null, RegraDeDivisaoDeVotos.ResultadoFavoravelAPessoaCandidata);
        PartesRecusadas(lidas).Should().Equal(("/etapas/0/regraDeDivisaoDeVotos", ProcessoSeletivoErrorCodes.RegraDeDivisaoDeVotosInvalida));
    }
}
