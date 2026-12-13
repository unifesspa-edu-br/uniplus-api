namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

public sealed class ProjecaoDasDeclaracoesDaBancaTests
{
    private static readonly DateTimeOffset Data = new(2027, 2, 1, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Sessao_Presencial_DevolveCodigoRotuloELocal()
    {
        SessaoDaBancaDto sessao = ProjecaoDasDeclaracoesDaBanca.Sessao("PRESENCIAL", "Sala 3", null)!;

        (sessao.Forma.Codigo, sessao.Forma.Rotulo, sessao.Local, sessao.EnderecoInstitucional).Should().Be(("PRESENCIAL", "Presencial", "Sala 3", null));
    }

    [Fact]
    public void Sessao_Videoconferencia_DevolveOEndereco()
    {
        SessaoDaBancaDto sessao = ProjecaoDasDeclaracoesDaBanca.Sessao("VIDEOCONFERENCIA", null, "https://sala.exemplo.test")!;

        (sessao.Forma.Rotulo, sessao.Local, sessao.EnderecoInstitucional).Should().Be(("Videoconferência", null, "https://sala.exemplo.test"));
    }

    [Fact]
    public void Sessao_NaoDeclarada_DevolveNulo()
    {
        ProjecaoDasDeclaracoesDaBanca.Sessao(null, null, null).Should().BeNull();
    }

    [Fact]
    public void Declaracao_ComLiberacao_DevolveOInstante()
    {
        ProjecaoDasDeclaracoesDaBanca.Declaracao(Data)!.Liberacao!.Data.Should().Be(Data);
    }

    [Fact]
    public void Declaracao_SemLiberacao_DevolveNulo()
    {
        ProjecaoDasDeclaracoesDaBanca.Declaracao(null).Should().BeNull();
    }
}
