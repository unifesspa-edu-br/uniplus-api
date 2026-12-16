namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static FaseDaRetificacaoDeTeste;

public sealed class ConferenciaDoProdutoJaPublicadoNaRetificacaoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_ItemPublicado_RecusaNoPonteiroComCodigoDoAto(bool naEtapa)
    {
        (FaseCronograma fase, EtapaProcesso etapa, IdentidadeDoItemDoEdital publicado) = Base(naEtapa);
        FieldError recusa = Conferir(fase, etapa, [publicado], Alteracao(fase, etapa, naEtapa, 1)).Should().ContainSingle().Subject;
        recusa.Field.Should().Be("/produto/bancaResponsavelChave");
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
        recusa.Error.Message.Should().Be("A banca responsável pelo item do ato Z_RESULTADO não pode ser alterada porque o item já foi publicado.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_OutroItemPublicadoOuPosicaoForaDaLista_NaoRecusa(bool naEtapa)
    {
        (FaseCronograma fase, EtapaProcesso etapa, IdentidadeDoItemDoEdital publicado) = Base(naEtapa);
        Conferir(fase, etapa, [publicado], Alteracao(fase, etapa, naEtapa, 0), Alteracao(fase, etapa, naEtapa, 2)).Should().BeEmpty();
        Conferir(fase, etapa, [], Alteracao(fase, etapa, naEtapa, 1)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_LugarAusenteOuOutroCampo_NaoRecusa(bool naEtapa)
    {
        (FaseCronograma fase, EtapaProcesso etapa, IdentidadeDoItemDoEdital publicado) = Base(naEtapa);
        AlteracoesDoDocumento.Alteracao alteracao = Alteracao(fase, etapa, naEtapa, 1);
        Conferir(fase, etapa, [publicado], alteracao with { Chave = "ausente" },
            alteracao with { Campo = "publicacoesPrevistas/1/atoCodigo" }).Should().BeEmpty();
    }

    private static (FaseCronograma, EtapaProcesso, IdentidadeDoItemDoEdital) Base(bool naEtapa)
    {
        ProdutoDaFase produtoDaFase = Preliminar("Z_RESULTADO");
        FaseCronograma fase = Fase(1, "PROVA", produtos: [produtoDaFase, Preliminar("A_RESULTADO")]);
        ProdutoDaEtapa produtoDaEtapa = ProdutoDaEtapa.Criar("Z_RESULTADO", PapelDaPublicacaoPrevista.Preliminar);
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "entrevista", 1m, fase.Codigo,
            produtoDaEtapa, ProdutoDaEtapa.Criar("A_RESULTADO", PapelDaPublicacaoPrevista.Preliminar));
        return (fase, etapa, naEtapa ? IdentidadeDoItemDoEdital.DaEtapa(etapa, produtoDaEtapa) : Item(fase, produtoDaFase));
    }

    private static AlteracoesDoDocumento.Alteracao Alteracao(FaseCronograma fase, EtapaProcesso etapa, bool naEtapa, int posicao) =>
        new(naEtapa ? "/etapas" : "/cronograma/fases", naEtapa ? etapa.Chave.Valor : fase.Chave.Valor,
            $"publicacoesPrevistas/{posicao}/bancaResponsavelChave", "/produto/bancaResponsavelChave", TipoDaAlteracao.CampoAlterado);

    private static IReadOnlyList<FieldError> Conferir(FaseCronograma fase, EtapaProcesso etapa, IdentidadeDoItemDoEdital[] publicados,
        params AlteracoesDoDocumento.Alteracao[] alteracoes) =>
        ConferenciaDoProdutoJaPublicadoNaRetificacao.Conferir(new(alteracoes), new([fase], [etapa], Dados(Iniciadas(), publicados)));
}
