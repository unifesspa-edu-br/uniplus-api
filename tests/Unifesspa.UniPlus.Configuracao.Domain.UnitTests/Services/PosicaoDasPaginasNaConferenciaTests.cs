namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport.ConteudosDoModeloDeTeste;
using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport.DeclaracoesDeModeloDeTeste;

public sealed class PosicaoDasPaginasNaConferenciaTests
{
    [Fact]
    public void Conferir_PaginaNaoLidaAntesDaPaginaComTituloVazio_UsaPosicaoDoPedido()
    {
        PaginaDoModelo pagina = Pagina() with { Titulo = "" };
        ConteudoDoModelo conteudo = new("Formulário", [pagina], [], [], [], []);
        PaginaLidaNaEstrutura estrutura = PaginaLidaNaEstrutura.DaEntrada(pagina.Codigo, pagina.Ordem, pagina.Tipo, pagina.Bloco);
        LeituraDoConteudoDoModelo leitura = new(false, [new(null, null, null, null), estrutura], [1], [], []);
        List<FieldError> erros = ConferenciaDoConteudoDoModelo.Conferir(DeOutraFaseObrigatoria, conteudo,
            DadosCalculadosDoCatalogo.Nenhum, leitura, new HashSet<string>(StringComparer.Ordinal));
        erros.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.paginas[1].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido));
    }
}
