namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ProcessosDeTeste;

public sealed class RegrasDaClassificacaoDoProcessoTests
{
    private static readonly Linha[] Linhas = [new("AC", 1)];

    [Fact(DisplayName = "As regras vêm da versão publicada: etapa, precisão, eliminações na ordem e áreas do desempate")]
    public void Da_ProcessoDoEnem_LeAVersaoPublicada()
    {
        VagasDeclaradas vagas = OfertasDeTeste.Vagas(Linhas);

        RegrasDaClassificacaoDoProcesso regras = RegrasDaClassificacaoDoProcesso.Da(Avaliacao(Falta, Corte), vagas);

        regras.Escolha.EtapaId.Should().Be(EtapaDoEnem.Id);
        regras.Escolha.Precisao.Should().Be(new PrecisaoDaNotaDoEdital(RegraDeArredondamentoDaNota.Truncar, 2));
        regras.Escolha.Eliminacoes.Should().Equal(Falta, Corte);
        regras.Escolha.AreasDeDesempateEmOrdem.Should().Equal(CandidatosDeTeste.AreasDoEdital);
        regras.CriteriosDesempate.Should().HaveCount(2);
        regras.Vagas.Should().BeSameAs(vagas);
    }

    [Fact(DisplayName = "Com regra sem cálculo não há regras, e a mensagem diz qual é")]
    public void Da_RegraSemCalculo_Lanca()
    {
        Action criar = static () => RegrasDaClassificacaoDoProcesso.Da(
            Avaliacao(Declaracao with { EscalaNotaFinal = 100m }, [EtapaDoEnem]), OfertasDeTeste.Vagas(Linhas));

        criar.Should().Throw<InvalidOperationException>().WithMessage("*EscalaDaNotaFinal*");
    }

    [Fact(DisplayName = "Sem o preenchimento das vagas ou a regra do momento não há regras")]
    public void Da_PreenchimentoNaoDeclarado_Lanca()
    {
        Action semPreenchimento = static () => RegrasDaClassificacaoDoProcesso.Da(Avaliacao(), OfertasDeTeste.VagasCom(Linhas, null));
        Action semMomento = static () => RegrasDaClassificacaoDoProcesso.Da(
            Avaliacao(), OfertasDeTeste.VagasCom(Linhas, OfertasDeTeste.Preenchimento(Linhas, OfertasDeTeste.NaOrdemDeclarada, null)));

        semPreenchimento.Should().Throw<InvalidOperationException>().WithMessage("*preenchimento das vagas*");
        semMomento.Should().Throw<InvalidOperationException>().WithMessage("*regra do momento*");
    }

    [Fact(DisplayName = "Sem a classificação declarada não há regras")]
    public void Da_ClassificacaoNaoDeclarada_Lanca()
    {
        Action criar = static () => RegrasDaClassificacaoDoProcesso.Da(new([EtapaDoEnem], [], null), OfertasDeTeste.Vagas(Linhas));

        criar.Should().Throw<InvalidOperationException>().WithMessage("*não declara a classificação*");
    }
}
