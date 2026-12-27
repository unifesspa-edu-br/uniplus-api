namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Interfaces;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

public sealed class ItemDoParecerPublicadoTests
{
    [Fact]
    public void ToString_NaoMostraAExigenciaNemAPessoaDaFamilia()
    {
        ConteudoDoItemDoParecer conteudo = new(Guid.CreateVersion7(), ResultadoDoItemDoParecer.NaoAceito, Guid.CreateVersion7(),
            ["9.14"], "Falta a assinatura.", ArquivosAnalisados.De([new string('a', 64)]))
        { DataDeEmissao = null, DataDeVencimento = null };
        ItemDoParecerPublicado item = new(Guid.CreateVersion7(), "membro-1", conteudo);

        item.ToString().Should().Be(nameof(ItemDoParecerPublicado));
    }
}
