namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class LimiteDoTipoDocumentoTests
{
    [Fact]
    public void Criar_TamanhoAcimaDoTeto_RecusaComValores()
    {
        Result<TipoDocumento> resultado = TipoDocumento.Criar(new DeclaracaoDoTipoDocumento("LAUDO", "Laudo", null, "SAUDE", ["PDF"], 25 * 1024 * 1024, ClassificacaoDeProtecao.Pessoal, "Comprovação documental.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal));
        resultado.Error!.Message.Should().Be("O tamanho máximo informado (25 MB) passa do limite de 20 MB que o sistema aceita.");
    }
}
