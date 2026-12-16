namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.GradeDeInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Selecao.Application.Services.GradeDeInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ConferenciaDasDistribuicoesTests
{
    private static readonly Guid OfertaId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid OutraOfertaId = Guid.Parse("00000000-0000-0000-0000-000000000002");

    [Fact]
    public void Conferir_OfertaForaDaGrade_Recusa() =>
        Mensagem(Grade(2), new(1, [Opcao(OutraOfertaId, 1, 1)])).Should().Contain($"Oferta {OutraOfertaId} ausente da grade");

    [Fact]
    public void Conferir_GradeSemOfertasEContagemEmOferta_Recusa() =>
        Mensagem(new(1, []), new(1, [Opcao(OfertaId, 1, 1)])).Should().Contain($"Oferta {OfertaId} ausente da grade");

    [Fact]
    public void Conferir_ModalidadeForaDaGrade_Recusa() =>
        Mensagem(Grade(2), new(1, [new(OfertaId, 1, 1, 0, [new("OUTRA", "Nome", 1)])]))
            .Should().Contain("modalidade ausente da grade");

    [Theory]
    [InlineData(1)]
    [InlineData(null)]
    public void Conferir_OrdemSuperiorOuOpcoesNulas_Recusa(int? numero) =>
        Mensagem(Grade(numero), new(0, [Opcao(OfertaId, 2, 0)])).Should().Contain("ordem 2 excede opções");

    [Fact]
    public void Conferir_TotalDaPrimeiraOpcaoDiferenteDoTotalEnviado_Recusa() =>
        Mensagem(Grade(2), new(2, [Opcao(OfertaId, 1, 1)])).Should().Contain("Inscrições da opção 1: 1; inscrições enviadas: 2");

    [Fact]
    public void Conferir_TotalDaSegundaOpcaoMaiorQuePrimeira_Recusa() =>
        Mensagem(Grade(2), new(1, [Opcao(OfertaId, 1, 1), Opcao(OfertaId, 2, 2)])).Should().Contain("Inscrições da opção 2: 2");

    [Fact]
    public void Conferir_InconsistenciasSimultaneas_AcumulaTodasAsMensagens()
    {
        ContagensDasDistribuicoes contagens = new(3,
            [Opcao(OutraOfertaId, 1, 1), new(OfertaId, 2, 2, 0, [new("OUTRA", "Nome", 2)])]);
        string mensagem = Mensagem(Grade(1), contagens);
        mensagem.Should().Contain($"Oferta {OutraOfertaId} ausente da grade");
        mensagem.Should().Contain("modalidade ausente da grade");
        mensagem.Should().Contain("ordem 2 excede opções");
        mensagem.Should().Contain("inscrições enviadas: 3");
        mensagem.Should().Contain("Inscrições da opção 2: 2");
    }

    private static string Mensagem(GradeDeInscricoesDoProcesso grade, ContagensDasDistribuicoes contagens)
    {
        Action conferir = () => ConferenciaDasDistribuicoes.Conferir(grade, contagens);
        return conferir.Should().Throw<InvalidOperationException>().Which.Message;
    }

    private static GradeDeInscricoesDoProcesso Grade(int? numero) => new(numero,
        [new(OfertaId, CopiaDaOfertaDeCurso.Criar("OFERTA", "Curso", "Grau", "Unidade", "Cidade", "REGULAR", ["MATUTINO"]).Value!,
            8, [new("AC", "Ampla", 8)])]);

    private static ContagemDaOpcaoDaOferta Opcao(Guid id, int ordem, long inscricoes) => new(id, ordem, inscricoes, 0, []);
}
