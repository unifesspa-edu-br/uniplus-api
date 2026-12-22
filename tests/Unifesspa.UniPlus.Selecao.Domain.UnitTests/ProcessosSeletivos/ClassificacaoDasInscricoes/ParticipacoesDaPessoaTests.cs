namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static PessoasDeTeste;
using static ProcessosDeTeste;

public sealed class ParticipacoesDaPessoaTests
{
    [Fact(DisplayName = "Quem tem direito ao Fator recebe o acréscimo, com um corte só")]
    public void Calcular_ComFator_CortaUmaVez()
    {
        Unica(Pessoa(Leandro, ComNota(700m)).PedindoOFator()).Nota.Should().Be(new NotaFinalDaOferta(805.00m, 700.00m, AcrescimoAplicado: true));
        Unica(Pessoa(Leandro, ComNota(800.019m)).PedindoOFator()).Nota!.Valor.Should().Be(920.02m);
        Unica(Pessoa(Leandro, ComNota(800.011m)).PedindoOFator()).Nota!.Valor.Should().Be(920.01m);
        Unica(Pessoa(Leandro, ComNota(700m))).Nota.Should().Be(new NotaFinalDaOferta(700.00m, 700.00m, AcrescimoAplicado: false));
    }

    [Fact(DisplayName = "A nota com o acréscimo passa de 1.000")]
    public void Calcular_ComFator_PassaDeMil() =>
        Unica(Pessoa(Leandro, ComNota(869.60m)).PedindoOFator()).Nota!.Valor.Should().Be(1000.04m);

    [Fact(DisplayName = "A edição eliminada não é usada, e a causa fica registrada")]
    public void Calcular_EliminadaEmUmaEdicao_UsaAOutra()
    {
        ParticipacaoNaOferta marlene = Unica(Pessoa(Marlene, ComRedacao(380m, 900m, 2024), ComNota(650m, 2025)), Corte, Falta);

        marlene.Nota!.Valor.Should().Be(650.00m);
        marlene.NotaAusente.Should().BeFalse();
        marlene.Edicoes!.Usada!.Comparada.Edicao.Edicao.Ano.Should().Be(2025);
        marlene.Edicoes.Comparadas[0].ValorComparado.Should().Be(796.00m);
        marlene.Edicoes.Comparadas[0].Eliminacoes.Should().ContainSingle().Which.Regra.Should().Be(Corte.Regra);
    }

    [Fact(DisplayName = "Eliminada em todas as edições não tem nota e guarda todas as causas")]
    public void Calcular_EliminadaEmTodas_GuardaTodasAsCausas()
    {
        ParticipacaoNaOferta marlene = Unica(Pessoa(Marlene, ComRedacao(380m, 900m, 2024), SemResultado(2025)), Corte, Falta);

        marlene.Nota.Should().BeNull();
        marlene.NotaAusente.Should().BeFalse();
        marlene.Edicoes!.Comparadas.SelectMany(static comparada => comparada.Eliminacoes).Select(static causa => causa.Regra)
            .Should().Equal(Corte.Regra, Falta.Regra);
    }

    [Fact(DisplayName = "Eliminada em uma edição e sem resultado na outra, sem regra de falta, é eliminada pela causa que existe")]
    public void Calcular_UmaEliminadaEOutraSemResultado_EliminadaPelaCausaQueExiste()
    {
        ParticipacaoNaOferta marlene = Unica(Pessoa(Marlene, ComRedacao(380m, 900m, 2024), SemResultado(2025)), Corte);

        marlene.Nota.Should().BeNull();
        marlene.NotaAusente.Should().BeFalse();
        marlene.Edicoes!.Comparadas.SelectMany(static comparada => comparada.Eliminacoes).Should().ContainSingle().Which.Regra.Should().Be(Corte.Regra);
    }

    [Fact(DisplayName = "Sem resultado e sem regra que elimine, a nota é ausente")]
    public void Calcular_SemResultadoSemRegraDeFalta_NotaAusente() =>
        Unica(Pessoa(Marlene, SemResultado()), Corte).Should().Match<ParticipacaoNaOferta>(static marlene => marlene.NotaAusente && marlene.Nota == null);

    [Fact(DisplayName = "Quem não indicou nenhuma edição tem a nota ausente")]
    public void Calcular_SemEdicaoIndicada_NotaAusente() =>
        Unica(Pessoa(Marlene), Corte, Falta).Should().Match<ParticipacaoNaOferta>(static marlene => marlene.NotaAusente && marlene.Edicoes == null);

    [Fact(DisplayName = "Com duas opções há uma participação em cada curso, na ordem das opções")]
    public void Calcular_DuasOpcoes_UmaParticipacaoEmCada()
    {
        Guid segunda = Guid.CreateVersion7();

        IReadOnlyList<ParticipacaoNaOferta> participacoes = Calcular(Pessoa(Helena, ComNota(700m)).Escolhendo(OfertasDeTeste.Oferta, segunda));

        participacoes.Select(static participacao => (participacao.OfertaCursoOrigemId, participacao.NumeroDaOpcao))
            .Should().Equal((OfertasDeTeste.Oferta, 1), (segunda, 2));
    }

    [Fact(DisplayName = "A edição indicada que a leitura não trouxe interrompe o cálculo")]
    public void Calcular_EdicaoIndicadaNaoLida_Lanca()
    {
        PessoaNoCalculo helena = Pessoa(Helena, ComNota(700m, 2024));
        PessoaNoCalculo semUmaEdicao = helena with { Dados = helena.Dados with { Edicoes = [.. helena.Dados.Edicoes, EdicaoDoEnemDaNota.De("2025")] } };
        PessoaNoCalculo semOCurso = helena with { EdicoesPorOferta = new Dictionary<Guid, IReadOnlyList<EdicaoDoEnemNaOferta>>() };

        Calculando(semUmaEdicao).Should().Throw<InvalidOperationException>().WithMessage("*edições do ENEM lidas*");
        Calculando(semOCurso).Should().Throw<InvalidOperationException>().WithMessage("*edições do ENEM lidas*");
    }

    [Fact(DisplayName = "A inscrição sem a 1ª opção de curso interrompe o cálculo")]
    public void Calcular_SemPrimeiraOpcao_Lanca()
    {
        PessoaNoCalculo helena = Pessoa(Helena, ComNota(700m));

        Calculando(helena with { Dados = helena.Dados with { Opcoes = OpcoesDeCursoDaInscricao.Reidratar(null, null) } })
            .Should().Throw<InvalidOperationException>().WithMessage("*1ª opção de curso*");
    }

    private static ParticipacaoNaOferta Unica(PessoaNoCalculo pessoa, params RegraEliminacao[] eliminacoes) =>
        Calcular(pessoa, eliminacoes).Should().ContainSingle().Which;

    private static Action Calculando(PessoaNoCalculo pessoa) => () => Calcular(pessoa);

    private static IReadOnlyList<ParticipacaoNaOferta> Calcular(PessoaNoCalculo pessoa, params RegraEliminacao[] eliminacoes) =>
        ParticipacoesDaPessoa.Calcular(RegrasDaClassificacaoDoProcesso.Da(Avaliacao(eliminacoes), ComFator(OfertasDeTeste.Vagas(new Linha("AC", 1)))), pessoa);
}
