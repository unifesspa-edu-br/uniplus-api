namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoCalculoDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class PareceresQueValemTests
{
    private static readonly CalculoDaClassificacao Primeiro = Registrar(Concluida());

    [Fact(DisplayName = "O parecer dado no próprio cálculo vale, e quem não tem parecer fica de fora")]
    public void Para_ParecerDoMesmoCalculo_Vale()
    {
        ParecerVigenteDaClassificacao vigente = Parecer(Primeiro, Fernanda);

        PareceresQueValem.Para(Primeiro, [vigente]).Should().ContainSingle()
            .Which.Should().Be(new KeyValuePair<Guid, ParecerDaClassificacao>(Identidade(Fernanda), vigente.Parecer));
    }

    [Fact(DisplayName = "Um cálculo novo pede parecer novo, mesmo que o resultado da inscrição seja igual")]
    public void Para_ParecerDeCalculoAnteriorComOMesmoResultado_NaoVale()
    {
        CalculoDaClassificacao segundo = Registrar(Concluida(), numero: 2);
        segundo.ResumoDoResultado.Should().Be(Primeiro.ResumoDoResultado);

        PareceresQueValem.Para(segundo, [Parecer(Primeiro, Fernanda), Parecer(Primeiro, SemEdicaoValida)]).Should().BeEmpty();
    }

    [Fact(DisplayName = "O parecer de quem não está no cálculo é ignorado")]
    public void Para_InscricaoForaDoCalculo_FicaDeFora() =>
        PareceresQueValem.Para(Registrar(Interrompida(), numero: 2), [Parecer(Primeiro, SemEdicaoValida)]).Should().BeEmpty();

    private static ParecerVigenteDaClassificacao Parecer(CalculoDaClassificacao calculo, int pessoa) => new(
        ParecerDaClassificacao.Registrar(calculo, calculo.Situacao(pessoa), Identidade(9101),
            new(Identidade(9102), ItensDoEditalDescumpridos.Criar(null, "itensDescumpridos").Value!, null), new("conta-da-banca", "Avaliador de Teste", Instante), null),
        calculo.Inscricoes.Single(inscricao => inscricao.InscricaoId == Identidade(pessoa)));
}
