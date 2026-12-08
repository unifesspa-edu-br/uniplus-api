namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Sementes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class ModalidadeDaConvocacaoNoCatalogoTests
{
    [Fact]
    public void Inscricao_CitaModalidadeDaConvocacaoDoCatalogo_RecusaDadoPosterior()
    {
        DadosCalculadosDoCatalogo catalogo = DadosCalculadosDoCatalogo.De(
            DadoCandidatoSeed.Itens.Select(static dado => (dado.Codigo, dado.Nome, dado.PontoResolucao, dado.Binding, dado.RegrasPadrao ?? [])));
        FieldError erro = ConferenciaDoConteudoDoModelo.Conferir(DeclaracaoDoFormulario.DaInscricao, Conteudo(), catalogo, LeituraDoConteudoDoModelo.Inteira(Conteudo()), new HashSet<string>(StringComparer.Ordinal))
            .Single(e => e.Error.Code == ModeloFormularioErrorCodes.DadoConhecidoDepoisDaInscricao);
        erro.Origem.Should().Be("MODALIDADE_CONVOCACAO");
        erro.Error.Message.Should().Be("O dado 'Modalidade da convocação' só fica conhecido depois da inscrição e não pode ser citado em regra do modelo de inscrição.");
    }

    private static ConteudoDoModelo Conteudo()
    {
        CondicaoDnf condicao = CondicaoDnf.Criar("MODALIDADE_CONVOCACAO", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        PaginaDoModelo pagina = new("DADOS", 0, TipoPaginaFormulario.Secao, null, "Dados", null, null, null);
        PaginaDoModelo revisao = new("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null);
        ItemDoModelo item = new("CAMPO", 0, "DADOS", new ApresentacaoDoCampo("CAMPO", TipoDeCampo.SimOuNao), null,
            new RegrasDoCampo(predicado, Obrigatoriedade.Sempre, []));
        return new("Inscrição", [pagina, revisao], [item], [], [], []);
    }
}
