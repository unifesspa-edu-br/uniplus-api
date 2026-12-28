namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class OpcoesDoRecursoSemBancaTests
{
    private static readonly Guid Banca = Guid.CreateVersion7();
    private static readonly Guid Versao = Guid.CreateVersion7();

    [Theory(DisplayName = "As opções acompanham a situação e o encerramento da banca")]
    [InlineData("UnidadeEscolheABanca", false, "Unidade", false, true, true)]
    [InlineData("UnidadeEscolheABanca", true, "Unidade", false, true, false)]
    [InlineData("Escolhida", false, "Sistema", true, false, true)]
    [InlineData("Escolhida", true, "Sistema", true, false, true)]
    [InlineData("DestinoNaoDefinido", false, "Sistema", false, true, true)]
    [InlineData("DestinoNaoDefinido", true, "Sistema", false, true, false)]
    [InlineData("SemBancaApta", false, "Sistema", true, true, true)]
    [InlineData("SemBancaApta", true, "Sistema", true, false, false)]
    [InlineData("QuemAvaliouDesconhecido", false, "Sistema", true, true, true)]
    [InlineData("QuemAvaliouDesconhecido", true, "Sistema", true, false, false)]
    [InlineData("ConvocacaoNaoEncontrada", false, null, false, false, false)]
    [InlineData("ConvocacaoNaoEncontrada", true, null, false, false, false)]
    [InlineData("AnaliseNaoIdentificada", false, null, false, false, false)]
    [InlineData("AnaliseNaoIdentificada", true, null, false, false, false)]
    [InlineData("BancasMudaram", false, null, false, false, false)]
    [InlineData("BancasMudaram", true, null, false, false, false)]
    public void DaChamada_SituacaoEEncerramento_DevolveOpcoes(
        string situacao, bool encerrada, string? quem, bool encaminhar, bool indicar, bool recebe)
    {
        HashSet<Guid> encerradas = encerrada ? [Banca] : [];
        OpcoesDoRecursoSemBanca opcoes = OpcoesDoRecursoSemBanca.DaChamada(Recurso(situacao), encerradas);
        (opcoes.QuemEscolheABanca?.ToString()).Should().Be(quem);
        opcoes.PodeEncaminhar.Should().Be(encaminhar);
        opcoes.PodeIndicar.Should().Be(indicar);
        opcoes.BancasQuePodemReceber.Contains(Banca).Should().Be(recebe);
        opcoes.BancasQuePodemReceber.Count.Should().Be(recebe ? 1 : 0);
    }

    [Theory(DisplayName = "Fora de chamada, apenas uma banca aberta permite encaminhar")]
    [InlineData(0, false, false)]
    [InlineData(0, true, false)]
    [InlineData(1, false, true)]
    [InlineData(1, true, false)]
    [InlineData(2, false, false)]
    [InlineData(2, true, false)]
    public void ForaDeChamada_QuantidadeEEncerramento_DevolveOpcoes(int quantidade, bool encerrada, bool encaminhar)
    {
        Guid[] possiveis = [.. new[] { Banca, Guid.CreateVersion7() }.Take(quantidade)];
        HashSet<Guid> encerradas = encerrada ? [Banca] : [];
        OpcoesDoRecursoSemBanca opcoes = OpcoesDoRecursoSemBanca.ForaDeChamada(possiveis, encerradas);
        opcoes.QuemEscolheABanca.Should().Be(QuemEscolheABancaDoRecurso.Sistema);
        opcoes.PodeEncaminhar.Should().Be(encaminhar);
        opcoes.PodeIndicar.Should().BeFalse();
        opcoes.BancasQuePodemReceber.SetEquals(encaminhar ? [Banca] : []).Should().BeTrue();
    }

    private static RecursoDeChamadaParaAUnidade Recurso(string situacao)
    {
        BancaDeclarada declarada = new(0, 1, TiposDeBancaCopiadosDeTeste.DeRecursos(), BancasDeTeste.Regra()) { Id = Banca };
        BancasDoRecurso bancas = new(Versao, [declarada], new HashSet<Guid> { Banca }, null)
        { Configuracao = new HabilitacaoComRecursoDeTeste().Publicar() };
        AptidaoParaOJulgamento aptidao = new([new(Banca, false, true, false)], null);
        SituacaoDoEncaminhamentoDaChamada codigo = Enum.Parse<SituacaoDoEncaminhamentoDaChamada>(situacao);
        DecisaoDoEncaminhamentoDaChamada decisao = codigo == SituacaoDoEncaminhamentoDaChamada.Escolhida
            ? DecisaoDoEncaminhamentoDaChamada.Escolhida(Banca, Versao) : DecisaoDoEncaminhamentoDaChamada.Aguarda(codigo);
        return new(decisao, bancas, aptidao);
    }
}
