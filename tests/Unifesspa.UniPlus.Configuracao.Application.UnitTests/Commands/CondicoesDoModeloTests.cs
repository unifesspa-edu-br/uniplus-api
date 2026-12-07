namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class CondicoesDoModeloTests
{
    [Fact]
    public void Conferir_DuasCondicoesDesconhecidas_RecusaCadaCondicaoNaOrdem()
    {
        CondicaoPrecondicaoInput primeira = new("DESCONHECIDO", "IGUAL", JsonSerializer.SerializeToElement(true));
        CondicaoPrecondicaoInput segunda = new("OUTRO", "IGUAL", JsonSerializer.SerializeToElement(true));
        ConteudoDoModeloInput entrada = new(
            [EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").ExibidaQuando([[primeira], [segunda]]).Construir()],
            [], [], [], [], "Habilitação");
        CatalogoDoModelo catalogo = CatalogoDoModelo.De([]);

        List<FieldError> recusas = ConferenciaDoModelo.Conferir(new LeituraDoConteudo(catalogo.Formatos).Ler(entrada), catalogo,
            new Dictionary<Guid, VersaoTermoConsentimentoView>(), VinculosDoModelo.Nenhum);

        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("paginas[0].exibicao[0][0].dado", "PredicadoDnf.DadoDesconhecido"),
            ("paginas[0].exibicao[1][0].dado", "PredicadoDnf.DadoDesconhecido"));
    }
}
