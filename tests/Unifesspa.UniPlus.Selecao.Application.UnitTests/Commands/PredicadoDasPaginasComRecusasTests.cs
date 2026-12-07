namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PredicadoDasPaginasComRecusasTests
{
    [Fact]
    public void ConferirExibicoes_CondicoesRecusadasEmClausulasDiferentes_DevolveTodasNasPosicoes()
    {
        PaginaDoFormularioInput pagina = EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS", 0).Construir() with { Exibicao = PredicadoComRecusasDeTeste.Condicoes() };
        PaginasDoFormularioLidas lidas = EscritaDasPaginasDoFormulario.Ler([pagina]);

        IEnumerable<FieldError> recusas = EscritaDasPaginasDoFormulario.ConferirExibicoes(lidas, PredicadoComRecusasDeTeste.Contexto());

        recusas.Select(static e => (e.Field, e.Error.Code, e.Origem)).Should().Equal(
            ("paginas[0].exibicao[0][0].dado", "PredicadoDnf.DadoDesconhecido", "DESCONHECIDO_UM"),
            ("paginas[0].exibicao[1][1].dado", "PredicadoDnf.DadoDesconhecido", "DESCONHECIDO_DOIS"));
    }
}
