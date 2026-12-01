namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class SituacaoDoArquivoDoCandidatoTests
{
    [Theory]
    [InlineData(SituacaoDoArquivoDoCandidato.Substituido, "SUBSTITUIDO")]
    [InlineData(SituacaoDoArquivoDoCandidato.Retirado, "RETIRADO")]
    public void Codigo_DoArquivoSolto_IdentificaSituacao(SituacaoDoArquivoDoCandidato situacao, string codigo) =>
        situacao.Codigo().Should().Be(codigo);
}
