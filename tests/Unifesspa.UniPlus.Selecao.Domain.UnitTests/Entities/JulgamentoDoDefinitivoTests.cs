namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class JulgamentoDoDefinitivoTests
{
    [Fact(DisplayName = "A criação registra os identificadores e gera UUID versão 7")]
    public void Criar_ComIdentificadoresValidos_RegistraOsDados()
    {
        Guid ato = Guid.CreateVersion7(), processo = Guid.CreateVersion7(), chamada = Guid.CreateVersion7();
        Guid inscricao = Guid.CreateVersion7(), julgamento = Guid.CreateVersion7();

        JulgamentoDoDefinitivo registro = JulgamentoDoDefinitivo.Criar(ato, processo, chamada, inscricao, julgamento);

        registro.Id.Version.Should().Be(7);
        (registro.AtoId, registro.ProcessoSeletivoId, registro.ChamadaId, registro.InscricaoId, registro.JulgamentoId)
            .Should().Be((ato, processo, chamada, inscricao, julgamento));
    }

    [Fact(DisplayName = "A criação aceita julgamento sem chamada")]
    public void Criar_SemChamada_RegistraAusencia()
    {
        JulgamentoDoDefinitivo registro = JulgamentoDoDefinitivo.Criar(
            Guid.NewGuid(), Guid.NewGuid(), null, Guid.NewGuid(), Guid.NewGuid());

        registro.ChamadaId.Should().BeNull();
    }

    [Theory(DisplayName = "A criação recusa cada identificador vazio")]
    [InlineData(0, "atoId")]
    [InlineData(1, "processoSeletivoId")]
    [InlineData(2, "chamadaId")]
    [InlineData(3, "inscricaoId")]
    [InlineData(4, "julgamentoId")]
    public void Criar_ComIdentificadorVazio_Recusa(int posicao, string parametro)
    {
        Guid[] ids = [Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7()];
        ids[posicao] = Guid.Empty;

        FluentActions.Invoking(() => JulgamentoDoDefinitivo.Criar(ids[0], ids[1], ids[2], ids[3], ids[4]))
            .Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be(parametro);
    }
}
