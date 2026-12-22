namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EncaminhamentoDaConvocacaoTests
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly ChamadaDosConvocados Chamada = new(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
    private static readonly ConvocacaoDaChamada Convocacao = new(Guid.CreateVersion7(), Guid.CreateVersion7(), 3, "LB_Q");

    [Fact]
    public void Criar_DadosCompletos_GuardaAChamadaEABanca()
    {
        Guid banca = Guid.CreateVersion7();

        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(Chamada, Convocacao, banca, Instante);

        encaminhamento.Id.Version.Should().Be(7);
        encaminhamento.Should().BeEquivalentTo(new { ChamadaId = Chamada.Id, Chamada.ProcessoSeletivoId, Chamada.VersaoConfiguracaoId });
        encaminhamento.Should().BeEquivalentTo(new { BancaId = banca, EncaminhadaEm = Instante });
    }

    [Fact]
    public void Criar_DadosCompletos_GuardaAConvocacao()
    {
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(Chamada, Convocacao, Guid.CreateVersion7(), Instante);

        encaminhamento.Should().BeEquivalentTo(new { ConvocacaoId = Convocacao.Id, Convocacao.InscricaoId, ModalidadeDeOrigemCodigo = "LB_Q", Posicao = 3 });
    }

    public static TheoryData<ChamadaDosConvocados, ConvocacaoDaChamada, Guid> SemUmIdentificador()
    {
        Guid banca = Guid.CreateVersion7();
        return new()
        {
            { Chamada with { Id = Guid.Empty }, Convocacao, banca },
            { Chamada with { ProcessoSeletivoId = Guid.Empty }, Convocacao, banca },
            { Chamada with { VersaoConfiguracaoId = Guid.Empty }, Convocacao, banca },
            { Chamada, Convocacao with { Id = Guid.Empty }, banca },
            { Chamada, Convocacao with { InscricaoId = Guid.Empty }, banca },
            { Chamada, Convocacao, Guid.Empty },
        };
    }

    [Theory]
    [MemberData(nameof(SemUmIdentificador))]
    public void Criar_SemUmIdentificador_Recusa(ChamadaDosConvocados chamada, ConvocacaoDaChamada convocacao, Guid banca) =>
        FluentActions.Invoking(() => EncaminhamentoDaConvocacao.Criar(chamada, convocacao, banca, Instante))
            .Should().Throw<ArgumentException>().WithParameterName("identificadores");

    [Theory]
    [InlineData("")]
    [InlineData("lb_q")]
    [InlineData("LB Q")]
    [InlineData("A123456789B123456789C123456789D123456789E123456789F1234567890")]
    public void Criar_ModalidadeForaDoFormato_Recusa(string modalidade) =>
        FluentActions.Invoking(() => EncaminhamentoDaConvocacao.Criar(Chamada, Convocacao with { ModalidadeDeOrigem = modalidade }, Guid.CreateVersion7(), Instante))
            .Should().Throw<ArgumentException>().WithParameterName("convocacao");

    [Fact]
    public void Avaliacao_DoEncaminhamento_ApontaParaEle()
    {
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(Chamada, Convocacao, Guid.CreateVersion7(), Instante);

        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(encaminhamento);

        avaliacao.EncaminhamentoId.Should().Be(encaminhamento.Id);
        avaliacao.Id.Should().NotBe(encaminhamento.Id);
    }
}
