namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class ConsultaDeVinculoNoModeloTests
{
    [Fact(DisplayName = "A tabela das consultas de vínculo só guarda a inscrição, a chamada, a resposta e quando ela veio")]
    public void Modelo_SoGuardaOQueSePrecisa()
    {
        ModeloDaSelecao.ComentarioDaTabela(typeof(ConsultaDeVinculoRecord)).Should().NotBeNullOrWhiteSpace();
        IReadOnlyList<ColunaDoModelo> colunas = ModeloDaSelecao.Colunas("consultas_de_vinculo");

        colunas.Select(static c => c.Nome).Should().BeEquivalentTo(
            "inscricao_id", "fase_chave", "numero_da_chamada", "possui_vinculo", "consultada_em");
        colunas.Should().OnlyContain(static c => !string.IsNullOrWhiteSpace(c.Comentario) && !c.Anulavel);
    }

    [Fact(DisplayName = "A chave é a inscrição e a chamada, para só uma resposta valer em cada chamada")]
    public void Modelo_ChaveDaInscricaoEDaChamada()
    {
        ModeloDaSelecao.Entidade(typeof(ConsultaDeVinculoRecord)).FindPrimaryKey()!.Properties.Select(static p => p.Name).Should().Equal(
            nameof(ConsultaDeVinculoRecord.InscricaoId), nameof(ConsultaDeVinculoRecord.FaseChave), nameof(ConsultaDeVinculoRecord.NumeroDaChamada));
        ModeloDaSelecao.SqlDaRestricao(typeof(ConsultaDeVinculoRecord), "ck_consultas_de_vinculo_numero_da_chamada")
            .Should().Contain("numero_da_chamada > 0");
    }
}
