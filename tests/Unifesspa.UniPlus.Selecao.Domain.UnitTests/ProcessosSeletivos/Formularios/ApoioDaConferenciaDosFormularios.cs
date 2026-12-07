namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ApoioDaConferenciaDosFormularios
{
    internal static PosicoesEnviadas Posicoes(params string[] itens) =>
        PosicoesEnviadas.DasOcorrencias([.. itens.Select(static (item, ordem) => new OcorrenciaEnviada(item, ordem, ordem))], [], []);

    internal static ConfiguracaoDeclarada Configuracao(FormularioProcesso[] formularios, DadoColetado[] itens) =>
        Configuracao(new(itens, [], formularios, [], [], [], null));

    internal static ConfiguracaoDeclarada Configuracao(FormularioProcesso[] formularios, DadoColetado[] itens, TermoExigidoFormulario[] termos) =>
        Configuracao(new(itens, [], formularios, termos, [], [], null));

    internal static ConfiguracaoDeclarada Configuracao(FormularioProcesso dono, FormularioProcesso outro, DadoColetado item,
        GrupoColetado grupo, TermoExigidoFormulario termo) => Configuracao(new([item], [grupo], [dono, outro], [termo], [], [], null));

    internal static ConfiguracaoDeclarada Configuracao(ColetaDeclarada coleta)
    {
        ConfiguracaoDeclarada anterior = ConfiguracaoDeclaradaDeTeste.Vazia();
        return new(anterior.Identidade, anterior.Cronograma, anterior.Avaliacao, anterior.Vagas, anterior.Exigencias, coleta, anterior.DivulgacaoETaxa);
    }
}
