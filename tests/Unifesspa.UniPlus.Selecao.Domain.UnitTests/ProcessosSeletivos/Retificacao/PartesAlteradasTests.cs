namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

public sealed class PartesAlteradasTests
{
    [Fact(DisplayName = "Sem diferenças, não há partes alteradas")]
    public void PartesAlteradas_SemMudanca_RetornaListaVazia() =>
        AlteracoesDoDocumento.Nenhuma.PartesAlteradas().Should().BeEmpty();

    [Fact(DisplayName = "Uma mudança no cronograma identifica o bloco")]
    public void PartesAlteradas_SomenteCronograma_RetornaCronograma()
    {
        AlteracoesDoDocumento alteracoes = new([Mudanca("/cronograma/fases/0/inicio")]);
        alteracoes.PartesAlteradas().Should().Equal(new ParteAlterada(DimensaoConformidade.Cronograma, "Cronograma", "/cronograma"));
    }

    [Fact(DisplayName = "Cronograma e vagas seguem a ordem do documento")]
    public void PartesAlteradas_CronogramaEVagas_PreservaOrdem()
    {
        AlteracoesDoDocumento alteracoes = new([Mudanca("/cronograma/fases/0/inicio"), Mudanca("/distribuicaoVagas/vagas")]);
        alteracoes.PartesAlteradas().Should().Equal(
            new ParteAlterada(DimensaoConformidade.Cronograma, "Cronograma", "/cronograma"),
            new ParteAlterada(DimensaoConformidade.DistribuicaoVagas, "Distribuição de vagas", "/distribuicaoVagas"));
    }

    [Fact(DisplayName = "Duas diferenças no mesmo bloco aparecem uma vez")]
    public void PartesAlteradas_DuasMudancasNaMesmaParte_NaoRepete()
    {
        AlteracoesDoDocumento alteracoes = new([Mudanca("/cronograma/fases/0/inicio"), Mudanca("/cronograma/fases/0/fim")]);
        alteracoes.PartesAlteradas().Should().ContainSingle().Which.Ponteiro.Should().Be("/cronograma");
    }

    [Fact(DisplayName = "Ao desfazer uma mudança, a parte deixa de aparecer")]
    public void PartesAlteradas_MudancaDesfeita_RemoveParte()
    {
        AlteracoesDoDocumento antes = new([Mudanca("/cronograma/inicio"), Mudanca("/distribuicaoVagas/vagas")]);
        AlteracoesDoDocumento depois = new([antes.Itens[1]]);
        depois.PartesAlteradas().Should().ContainSingle().Which.Nome.Should().Be("Distribuição de vagas");
    }

    [Fact(DisplayName = "Bloco desconhecido conserva a falha de programação")]
    public void PartesAlteradas_BlocoDesconhecido_LancaExcecao()
    {
        AlteracoesDoDocumento alteracoes = new([Mudanca("/desconhecido/campo")]);
        Action consultar = () => alteracoes.PartesAlteradas();
        consultar.Should().Throw<ArgumentOutOfRangeException>();
    }

    private static AlteracoesDoDocumento.Alteracao Mudanca(string ponteiro) =>
        new(ponteiro, null, null, ponteiro, TipoDaAlteracao.CampoAlterado);
}
