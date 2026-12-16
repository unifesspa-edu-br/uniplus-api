namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class MudancaDaBancaResponsavelDoProdutoTests
{
    [Theory]
    [InlineData("/cronograma/fases", false, 0)]
    [InlineData("/etapas", true, 12)]
    public void De_BancaResponsavelAlterada_RetornaLugarPosicaoEPonteiro(string bloco, bool naEtapa, int posicao)
    {
        AlteracoesDoDocumento.Alteracao alteracao = new(bloco, "lugar", $"publicacoesPrevistas/{posicao}/bancaResponsavelChave", "/ponteiro", TipoDaAlteracao.CampoAlterado);

        MudancaDaBancaResponsavelDoProduto.De(alteracao).Should().Be(new MudancaDaBancaResponsavelDoProduto(naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase, "lugar", posicao, "/ponteiro"));
    }

    [Theory]
    [InlineData("publicacoesPrevistas/0/atoCodigo")]
    [InlineData("publicacoesPrevistas/0/papel")]
    [InlineData("bancasQuePublicamChaves/0")]
    [InlineData("publicacoesPrevistas/1")]
    [InlineData("publicacoesPrevistas")]
    [InlineData("publicacoesPrevistas/-1/bancaResponsavelChave")]
    [InlineData("publicacoesPrevistas/+1/bancaResponsavelChave")]
    [InlineData("publicacoesPrevistas/abc/bancaResponsavelChave")]
    [InlineData("publicacoesPrevistas/2147483648/bancaResponsavelChave")]
    [InlineData("publicacoesPrevistas//bancaResponsavelChave")]
    [InlineData("publicacoesPrevistas/0/bancaResponsavelChave/outro")]
    [InlineData(null)]
    public void De_OutroCampo_RetornaNulo(string? campo)
    {
        AlteracoesDoDocumento.Alteracao alteracao = new("/cronograma/fases", "lugar", campo, "/ponteiro", TipoDaAlteracao.CampoAlterado);

        MudancaDaBancaResponsavelDoProduto.De(alteracao).Should().BeNull();
    }

    [Theory]
    [InlineData(TipoDaAlteracao.ParteIncluida)]
    [InlineData(TipoDaAlteracao.ParteRetirada)]
    [InlineData(TipoDaAlteracao.OrdemAlterada)]
    public void De_OutroTipoDeAlteracao_RetornaNulo(TipoDaAlteracao tipo)
    {
        AlteracoesDoDocumento.Alteracao alteracao = new("/etapas", "lugar", "publicacoesPrevistas/0/bancaResponsavelChave", "/ponteiro", tipo);

        MudancaDaBancaResponsavelDoProduto.De(alteracao).Should().BeNull();
    }

    [Theory]
    [InlineData("/cronograma/fases", null)]
    [InlineData("/cronograma/fases", "")]
    [InlineData("/outro", "lugar")]
    public void De_SemLugarReconhecido_RetornaNulo(string bloco, string? chave)
    {
        AlteracoesDoDocumento.Alteracao alteracao = new(bloco, chave, "publicacoesPrevistas/0/bancaResponsavelChave", "/ponteiro", TipoDaAlteracao.CampoAlterado);

        MudancaDaBancaResponsavelDoProduto.De(alteracao).Should().BeNull();
    }
}
