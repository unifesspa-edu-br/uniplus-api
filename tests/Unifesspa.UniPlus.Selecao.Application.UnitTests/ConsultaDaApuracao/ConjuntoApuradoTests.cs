namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ConsultaDaApuracao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed class ConjuntoApuradoTests
{
    [Fact]
    public void Filtrar_LinhaSemNumero_NaoCorrespondeAoNumeroPedido()
    {
        LinhaApurada linha = LinhaApurada.De(null, new InscricaoNaoApurada(Guid.NewGuid(), new DomainError("erro", "interno")));
        new FiltroDaApuracao(null, null, "A").Admite(linha).Should().BeFalse();
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData(SugestaoNaApuracao.Deferir, 1)]
    [InlineData(SugestaoNaApuracao.NaoDeferir, 1)]
    [InlineData(SugestaoNaApuracao.SemSugestao, 1)]
    public void Filtrar_Sugestao_SelecionaCorrespondentes(SugestaoNaApuracao? sugestao, int total)
    {
        ConjuntoApurado conjunto = Criar();
        conjunto.Filtrar(new(sugestao, null, null)).Total.Should().Be(total);
    }

    [Fact]
    public void Filtrar_NumeroComSugestao_ExigeCorrespondenciaOrdinal()
    {
        ConjuntoApurado conjunto = Criar();
        conjunto.Filtrar(new(SugestaoNaApuracao.Deferir, null, "A")).Total.Should().Be(1);
        conjunto.Filtrar(new(SugestaoNaApuracao.Deferir, null, "a")).Total.Should().Be(0);
    }

    [Fact]
    public void Criar_IdsRepetidos_Recusa()
    {
        LinhaApurada linha = Criar().Itens[0];
        Action criar = () => _ = new ConjuntoApurado([linha, linha]);
        criar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void De_ErroDesconhecido_NaoExpoeMensagem()
    {
        LinhaApurada linha = LinhaApurada.De("C", new InscricaoNaoApurada(Guid.NewGuid(), new DomainError("outro", "segredo")));
        linha.Causa.Should().Be(CausaDaRecusaDaApuracao.EnquadramentoIndisponivel);
        linha.Proposta.Should().BeNull();
    }

    [Fact]
    public void De_CondicaoNaoDisponivel_IndicaEnquadramentoIndisponivel()
    {
        LinhaApurada linha = LinhaApurada.De("C", new InscricaoNaoApurada(Guid.NewGuid(),
            new DomainError(HomologacaoDasInscricoesErrorCodes.CondicaoNaoDisponivel, "interno")));
        linha.Causa.Should().Be(CausaDaRecusaDaApuracao.EnquadramentoIndisponivel);
    }

    [Fact]
    public void De_EvidenciaNaoLida_TraduzCodigo()
    {
        LinhaApurada linha = LinhaApurada.De("C", new InscricaoNaoApurada(Guid.NewGuid(),
            new DomainError(HomologacaoDasInscricoesErrorCodes.EvidenciaDaEdicaoNaoLida, "interno")));
        linha.Causa.Should().Be(CausaDaRecusaDaApuracao.EvidenciaDaEdicaoNaoLida);
    }

    [Fact]
    public void Criar_ListaMutada_PreservaOrdemEConteudo()
    {
        List<LinhaApurada> linhas = [.. Criar().Itens.Reverse()];
        ConjuntoApurado conjunto = new(linhas);
        linhas.Clear();
        conjunto.Total.Should().Be(3);
        conjunto.Itens.Select(static linha => linha.InscricaoId).Should().BeInAscendingOrder();
    }

    [Fact]
    public void De_EvidenciaDaInscricaoNaoLida_TraduzCodigo()
    {
        LinhaApurada linha = LinhaApurada.De("C", new InscricaoNaoApurada(Guid.NewGuid(),
            new DomainError(HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida, "interno")));
        linha.Causa.Should().Be(CausaDaRecusaDaApuracao.EvidenciaDaInscricaoNaoLida);
    }

    [Fact]
    public void De_AlternativasMutadas_PreservaProposta()
    {
        List<IReadOnlyList<AvaliacaoDaCondicao>> alternativas = [[]];
        PropostaDaInscricao proposta = new(Guid.NewGuid(), SugestaoDaHomologacao.Deferir, alternativas, null);
        LinhaApurada linha = LinhaApurada.De("A", proposta);
        alternativas.Clear();
        linha.Proposta!.Alternativas.Should().ContainSingle();
    }

    [Theory]
    [InlineData(null, "A", true)]
    [InlineData(null, "B", true)]
    [InlineData(null, "C", true)]
    [InlineData(SugestaoNaApuracao.Deferir, "A", true)]
    [InlineData(SugestaoNaApuracao.Deferir, "B", false)]
    [InlineData(SugestaoNaApuracao.Deferir, "C", false)]
    [InlineData(SugestaoNaApuracao.NaoDeferir, "A", false)]
    [InlineData(SugestaoNaApuracao.NaoDeferir, "B", true)]
    [InlineData(SugestaoNaApuracao.NaoDeferir, "C", false)]
    [InlineData(SugestaoNaApuracao.SemSugestao, "A", false)]
    [InlineData(SugestaoNaApuracao.SemSugestao, "B", false)]
    [InlineData(SugestaoNaApuracao.SemSugestao, "C", true)]
    public void Admite_SugestaoENumero_SelecionaLinhaEsperada(SugestaoNaApuracao? sugestao, string numero, bool esperada)
    {
        LinhaApurada linha = Criar().Itens.Single(item => item.NumeroDaInscricao == numero);
        new FiltroDaApuracao(sugestao, null, numero).Admite(linha).Should().Be(esperada);
    }

    [Theory]
    [InlineData(CausaDaRecusaDaApuracao.EvidenciaDaInscricaoNaoLida, "EVIDENCIA_DA_INSCRICAO_NAO_LIDA", "A evidência do retorno do INEP não foi lida para a inscrição")]
    [InlineData(CausaDaRecusaDaApuracao.EvidenciaDaEdicaoNaoLida, "EVIDENCIA_DA_EDICAO_NAO_LIDA", "A evidência de uma edição exigida pela regra não foi lida")]
    [InlineData(CausaDaRecusaDaApuracao.EnquadramentoIndisponivel, "ENQUADRAMENTO_INDISPONIVEL", "O enquadramento da inscrição não pôde ser calculado")]
    public void Causa_CodigoERotulo_CorrespondemAoContrato(CausaDaRecusaDaApuracao causa, string codigo, string rotulo)
    {
        causa.Codigo().Should().Be(codigo);
        causa.Rotulo().Should().Be(rotulo);
    }

    private static ConjuntoApurado Criar() => new([
        LinhaApurada.De("A", new PropostaDaInscricao(Guid.NewGuid(), SugestaoDaHomologacao.Deferir, [], null)),
        LinhaApurada.De("B", new PropostaDaInscricao(Guid.NewGuid(), SugestaoDaHomologacao.NaoDeferir, [], null)),
        LinhaApurada.De("C", new InscricaoNaoApurada(Guid.NewGuid(), new DomainError("erro", "interno"))),
    ]);
}
