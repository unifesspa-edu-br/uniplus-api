namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;

using static PessoasDeTeste;
using static ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class SituacaoDaOfertaNoCalculoTests
{
    private static readonly Guid CursoA = Identidade(1);
    private static readonly Guid CursoB = Identidade(2);
    private static readonly Linha[] DuasModalidades = [new("AC", 1), new("LI_EP", 1)];
    private static readonly DateOnly MesmoDia = new(2001, 5, 6);

    [Fact(DisplayName = "A disputa pela última vaga interrompe a oferta em que ocorre, mesmo com vagas não calculadas, e a outra fica concluída")]
    public void Situacao_EmpateEmUmaOferta_SoElaFicaInterrompida()
    {
        IReadOnlyList<ClassificacaoDaOferta> ofertas = Classificar(
            Pessoa(Fernanda, ComNota(700m)).NascidaEm(MesmoDia).Escolhendo(CursoA), Pessoa(Helena, ComNota(700m)).NascidaEm(MesmoDia).Escolhendo(CursoA),
            Pessoa(Leandro, ComNota(600m)).Escolhendo(CursoB));

        ofertas[0].Vagas.Sum(static vagas => vagas.NaoCalculadas).Should().Be(1);
        ofertas.Select(static oferta => oferta.Situacao).Should().Equal(
            SituacaoDaOfertaNoCalculo.InterrompidaPorEmpate, SituacaoDaOfertaNoCalculo.Concluida);
    }

    [Fact(DisplayName = "A vaga sem candidato não impede a conclusão da oferta")]
    public void Situacao_VagaSemCandidato_Concluida()
    {
        IReadOnlyList<ClassificacaoDaOferta> ofertas = Classificar(Pessoa(Leandro, ComNota(600m)).Escolhendo(CursoA));

        ofertas[1].Vagas.Sum(static vagas => vagas.SemCandidato).Should().Be(2);
        ofertas.Should().OnlyContain(static oferta => oferta.Situacao == SituacaoDaOfertaNoCalculo.Concluida);
    }

    [Fact(DisplayName = "Vaga não calculada sem disputa na própria oferta depende de outra")]
    public void Situacao_VagaNaoCalculadaSemDisputa_DependeDeOutraOferta() =>
        new ClassificacaoDaOferta(CursoA, [], [new("AC", 1, 1, 0, 0, 0, null), new("LI_EP", 2, 1, 0, 0, 1, null)], [], null)
            .Situacao.Should().Be(SituacaoDaOfertaNoCalculo.DependeDeOutraOferta);

    [Fact]
    public void SituacaoDaOfertaNoCalculo_Valores_CodigosPublicados() =>
        Enum.GetValues<SituacaoDaOfertaNoCalculo>().ToDictionary(static v => v, static v => v.Codigo())
            .Should().Equal(new Dictionary<SituacaoDaOfertaNoCalculo, string>
            {
                [SituacaoDaOfertaNoCalculo.Concluida] = "CONCLUIDA",
                [SituacaoDaOfertaNoCalculo.InterrompidaPorEmpate] = "INTERROMPIDA_POR_EMPATE",
                [SituacaoDaOfertaNoCalculo.DependeDeOutraOferta] = "DEPENDE_DE_OUTRA_OFERTA",
            });

    private static IReadOnlyList<ClassificacaoDaOferta> Classificar(params PessoaNoCalculo[] pessoas) =>
        ClassificacaoDoProcesso.Calcular(RegrasDaClassificacaoDoProcesso.Da(Avaliacao(Corte, Falta), Cursos(1, DuasModalidades, CursoA, CursoB)), pessoas)
            .Should().BeAssignableTo<ClassificacaoCalculada>().Which.Ofertas;
}
