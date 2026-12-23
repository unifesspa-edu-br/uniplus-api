namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static OfertasDeTeste;

public sealed class OcupacaoDaOfertaTests
{
    [Fact(DisplayName = "Cotista com nota para a ampla concorrência ocupa a vaga da AC, e a LI_EP vai ao cotista seguinte")]
    public void Ocupar_CotistaComAMaiorNota_OcupaAAmplaConcorrencia() =>
        Concluida(Ocupar(Vagas(new Linha("AC", 2), new Linha("LI_EP", 1, "AC")), "AC LI_EP", "AC", "AC", "AC LI_EP"))
            .Should().Equal((1, "AC", "AC"), (2, "AC", "AC"), (4, "LI_EP", "LI_EP"));

    [Fact(DisplayName = "Pessoa com deficiência cotista ocupa a LI_PCD, que vem antes, e a AC_PCD vai a quem só concorre nela")]
    public void Ocupar_PessoaComDeficienciaCotista_OcupaAPrimeiraModalidadeDaOrdem() =>
        Concluida(Ocupar(Vagas(new("LI_PCD", 1, "AC"), new("LB_PCD", 1, "AC"), new("AC_PCD", 1, "AC")),
                "AC_PCD LI_PCD LB_PCD", "AC_PCD", "AC_PCD LI_PCD LB_PCD"))
            .Should().Equal((1, "LI_PCD", "LI_PCD"), (3, "LB_PCD", "LB_PCD"), (2, "AC_PCD", "AC_PCD"));

    [Fact(DisplayName = "A vaga sem candidato vai ao primeiro destino que tenha candidato e guarda as duas modalidades")]
    public void Ocupar_VagaSemCandidato_VaiAoPrimeiroDestinoComCandidato() =>
        Concluida(Ocupar(Vagas(new("LB_Q", 1, "LB_PPI", "LB_PCD", "AC"), new("LB_PPI", 0, "AC"), new("LB_PCD", 0, "AC"), new("AC", 0)), "AC", "AC LB_PCD"))
            .Should().Equal((2, "LB_Q", "LB_PCD"));

    [Fact(DisplayName = "A vaga é remanejada antes de passar à modalidade seguinte, mesmo com 0 vagas no destino")]
    public void Ocupar_VagaRemanejada_EOcupadaAntesDaModalidadeSeguinte() =>
        Concluida(Ocupar(Vagas(new("LB_Q", 2, "LB_PPI"), new("LB_PPI", 1)), "LB_PPI", "LB_PPI", "LB_PPI"))
            .Should().Equal((1, "LB_Q", "LB_PPI"), (2, "LB_Q", "LB_PPI"), (3, "LB_PPI", "LB_PPI"));

    [Fact(DisplayName = "Percorrida a linha inteira sem candidato, a vaga fica sem preenchimento")]
    public void Ocupar_NenhumDestinoComCandidato_ContaAVagaSemCandidato()
    {
        OcupacaoConcluida resultado = (OcupacaoConcluida)Ocupar(Vagas(new("LB_Q", 2, "LB_PPI"), new("LB_PPI", 0), new("AC", 3)), "AC", "AC LB_PPI");

        Preenchidas(resultado.Preenchidas).Should().Equal((2, "LB_Q", "LB_PPI"), (1, "AC", "AC"));
        resultado.SemCandidato.Should().Equal(new Dictionary<string, int> { ["LB_Q"] = 1, ["LB_PPI"] = 0, ["AC"] = 2 });
    }

    [Fact(DisplayName = "A vaga da AC_I sem candidato vai a quem concorre na AC_Q; sem candidato nas duas, fica sem preenchimento")]
    public void Ocupar_AcrescimoIndigenaEQuilombola_RemanejaEntreOPar()
    {
        VagasDeclaradas vagas = Vagas(new("AC_I", 1, "AC_Q"), new("AC_Q", 1, "AC_I"));

        Concluida(Ocupar(vagas, "AC_Q", "AC_Q")).Should().Equal((1, "AC_I", "AC_Q"), (2, "AC_Q", "AC_Q"));
        ((OcupacaoConcluida)Ocupar(vagas)).SemCandidato.Values.Should().Equal(1, 1);
    }

    [Fact(DisplayName = "Sem o preenchimento ou sem a regra do momento na versão publicada, a ocupação é impedida")]
    public void Ocupar_VersaoSemOPreenchimentoOuOMomento_Impede()
    {
        Linha[] linhas = [new("AC", 1)];

        Ocupar(VagasCom(linhas, null), "AC").Should().Be(new OcupacaoImpedidaPelaVersao(FaltaNaVersaoPublicada.PreenchimentoDasVagas));
        Ocupar(VagasCom(linhas, Preenchimento(linhas, NaOrdemDeclarada, null)), "AC")
            .Should().Be(new OcupacaoImpedidaPelaVersao(FaltaNaVersaoPublicada.RegraDoMomentoDoRemanejamento));
    }

    [Fact(DisplayName = "Regra que o cálculo não conhece interrompe a ocupação")]
    public void Ocupar_RegraDesconhecida_Lanca()
    {
        Linha[] linhas = [new("AC", 1)];
        ReferenciaRegra desconhecida = DistribuicaoDeVagasDeTeste.Regra("REGRA_SEM_FUNCAO");

        Recusar(VagasCom(linhas, Preenchimento(linhas, desconhecida, NaHora)), "*REGRA_SEM_FUNCAO*v1*", "AC");
        Recusar(VagasCom(linhas, Preenchimento(linhas, NaOrdemDeclarada, desconhecida)), "*REGRA_SEM_FUNCAO*v1*", "AC");
    }

    [Fact(DisplayName = "O remanejamento depois da 2ª opção não tem cálculo aqui: a ocupação para, em vez de deixar vaga sem remanejar")]
    public void Ocupar_RemanejamentoDepoisDaSegundaOpcao_Lanca()
    {
        Linha[] linhas = [new("AC", 1)];

        Recusar(VagasCom(linhas, Preenchimento(linhas, NaOrdemDeclarada, DepoisDaSegundaOpcao)), "*REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO*v1*", "AC");
    }

    [Fact(DisplayName = "Modalidade da oferta fora da ordem, ou da pessoa fora da oferta, é defeito de quem chama")]
    public void Ocupar_ModalidadeForaDoLugar_Lanca()
    {
        Linha[] linhas = [new("AC", 1), new("LB_Q", 1)];

        Recusar(VagasCom(linhas, Preenchimento([linhas[0]], NaOrdemDeclarada, NaHora)), "*LB_Q*", "AC");
        Recusar(Vagas(linhas), "*inscrição*modalidade*", "LB_PPI");
        FluentActions.Invoking(() => OcupacaoDaOferta.Ocupar(Vagas(linhas), Oferta, Ordem(1, static _ => null), Modalidades([])))
            .Should().Throw<InvalidOperationException>();
    }

    [Fact(DisplayName = "Oferta que não está na versão publicada é defeito de quem chama")]
    public void Ocupar_OfertaDesconhecida_Lanca() =>
        FluentActions.Invoking(() => OcupacaoDaOferta.Ocupar(Vagas(new Linha("AC", 1)), Guid.Empty, Ordem(0, static _ => null), Modalidades([])))
            .Should().Throw<InvalidOperationException>().WithMessage("*oferta*");

    [Fact(DisplayName = "A modalidade da ordem do processo que a oferta não tem é pulada")]
    public void Ocupar_ModalidadeQueAOfertaNaoTem_EPulada()
    {
        Linha[] daOferta = [new("AC", 1)];
        PreenchimentoDasVagas doProcesso = Preenchimento([new("LB_Q", 0, "AC"), .. daOferta], NaOrdemDeclarada, NaHora);

        ((OcupacaoConcluida)Ocupar(VagasCom(daOferta, doProcesso))).SemCandidato.Should().Equal(new Dictionary<string, int> { ["AC"] = 1 });
    }

    private static void Recusar(VagasDeclaradas vagas, string mensagem, string modalidades) =>
        FluentActions.Invoking(() => Ocupar(vagas, modalidades)).Should().Throw<InvalidOperationException>().WithMessage(mensagem);

    private static IEnumerable<(int, string, string)> Concluida(ResultadoDaOcupacao resultado) => Preenchidas(((OcupacaoConcluida)resultado).Preenchidas);
}
