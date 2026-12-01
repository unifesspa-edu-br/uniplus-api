namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;

/// <summary>Grava as opções de um dado de vários valores, com opções do processo e sem limites declarados, como os cenários de teste pedem.</summary>
internal static class OpcoesDoDadoDeTeste
{
    internal static Result DefinirOpcoesSemLimites(
        this ProcessoSeletivo processo, string dadoCodigo, IReadOnlyList<OpcaoDoDado> opcoes, IReadOnlyCollection<string>? agregados = null) =>
        processo.DefinirOpcoesDoDado(
            dadoCodigo, [.. opcoes.Select((o, i) => new OpcaoNoDocumento(i, o.Codigo, o.Rotulo))], quantidadeMinimaDeEscolhas: null, quantidadeMaximaDeEscolhas: null,
            new DadoDoCatalogoParaOpcoes(OpcoesVemDoProcesso: true, AceitaVariosValores: true, agregados ?? [], "Nome do dado"),
            CatalogoDeLeiautesDoInep.Padrao);
}
