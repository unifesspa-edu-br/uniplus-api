namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport.ConteudosDoModeloDeTeste;
using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport.DeclaracoesDeModeloDeTeste;

public sealed class EstruturaDoModeloComRecusasTests
{
    [Fact]
    public void Conferir_SemBlocoEItemForaDeSecao_DevolveAsDuasRecusas()
    {
        ConteudoDoModelo conteudo = new("Formulário", [Pagina()], [Item("DADO") with { PaginaCodigo = null }], [], [], []);

        List<FieldError> erros = ConferenciaDoConteudoDoModelo.Conferir(DeOutraFaseObrigatoria, conteudo,
            DadosCalculadosDoCatalogo.Nenhum, LeituraDoConteudoDoModelo.Inteira(conteudo), new HashSet<string>(StringComparer.Ordinal));

        erros.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente),
            ("conteudo.itens[0].paginaCodigo", EstruturaFormularioErrorCodes.ItemForaDeSecao));
    }
}
