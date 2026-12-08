namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRegraDeHomologacaoDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

public sealed class EnquadramentoComCondicaoRecusadaTests
{
    private const string Campo = CampoDaRegra + ".alternativas[0].condicoes[0].enquadramento";

    [Fact]
    public async Task DefinirFases_CondicaoRecusadaEOutrasInvalidas_ApresentaTodasAsRecusas()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComAtendimento();
        FaseCronograma[] fases = [.. cenario.Processo.CronogramaFases];
        CondicaoPrecondicaoInput defeito = new("CONDICAO_ATENDIMENTO", "INEXISTENTE", JsonSerializer.SerializeToElement("OPCAO"));
        CondicaoPrecondicaoInput valor = new("CONDICAO_ATENDIMENTO", "IGUAL", JsonSerializer.SerializeToElement("NAO_OFERTADA"));
        CondicaoPrecondicaoInput desconhecido = new("DADO_DESCONHECIDO", "IGUAL", JsonSerializer.SerializeToElement("OPCAO"));
        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, Regra(alternativas: [Alternativa(Condicao(enquadramento: [[defeito, valor], [desconhecido]]))])));
        Recusas(resultado).Should().Equal(
            ($"{Campo}[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ($"{Campo}[0][1].valor", "PredicadoDnf.ValorForaDoDominio"),
            ($"{Campo}[1][0].dado", "PredicadoDnf.DadoDesconhecido"));
        cenario.Processo.CronogramaFases.Should().Equal(fases);
    }

    [Fact]
    public async Task DefinirFases_UmOperadorInexistente_ApresentaARecusaOriginal()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();
        CondicaoPrecondicaoInput defeito = new(DadoDoVocabulario, "INEXISTENTE", JsonSerializer.SerializeToElement(true));
        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, Regra(alternativas: [Alternativa(Condicao(enquadramento: [[defeito]]))])));
        Recusas(resultado).Should().Equal(($"{Campo}[0][0].operador", "CondicaoDnf.OperadorInvalido"));
        resultado.Errors.Single().Error.Message.Should().Be("O operador informado não é reconhecido.");
        cenario.Processo.CronogramaFases.Should().BeEmpty();
    }

    private static CenarioDoCronogramaDeFases CenarioComAtendimento()
    {
        CenarioDaAplicacaoDoModeloDeFormulario modelo = ModalidadeNaAplicacaoDoModeloDeTeste.Cenario();
        modelo.DeclararAtendimentoEspecializado();
        return CenarioDoCronogramaDeFases.Para(modelo.Processo)
            .ComTipoDeAto(TipoAtoDaClassificacao()).ComDadosNoCatalogo([.. modelo.Catalogo]);
    }
}
