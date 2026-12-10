namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Publicacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PrecondicaoDaRetificacaoTextoTests
{
    [Fact]
    public void ExigirPrecondicaoDaRetificacao_Ausente_ExplicaComoProsseguir()
    {
        Result resultado = TransicoesDaVersao.ExigirPrecondicaoDaRetificacao(PrecondicaoIfMatch.Ausente);

        resultado.Error!.Code.Should().Be(PrecondicaoErrorCodes.Requerida);
        TextoSemTermosTecnicosDeTeste.Conferir(resultado.Error.Message, "Exporte de novo a versão atual do processo e tente de novo.");
    }
}
