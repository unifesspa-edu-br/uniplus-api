namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Results;

using DocumentoDaConfiguracao;

using Domain.Entities;
using Domain.ProcessosSeletivos.Retificacao;

using ExportacaoDaVersaoPublicada;

/// <summary>
/// Compara o documento enviado com o que a versão base grava: a versão é projetada no mesmo documento que a exportação
/// entrega, e os dois passam pela mesma normalização, de modo que a diferença só em campo de leitura (rótulos, nomes e
/// identificadores gerados) não conta. As partes se casam pela chave e o resultado diz o bloco, a parte, o campo e o ponteiro.
/// </summary>
public sealed class ComparacaoComAVersaoBase(IProjecaoDaVersaoPublicada projecao, IEsquemaDoDocumentoDaConfiguracao esquema)
{
    internal AlteracoesDoDocumento Comparar(VersaoConfiguracao versaoBase, JsonObject enviado)
    {
        ArgumentNullException.ThrowIfNull(versaoBase);
        ArgumentNullException.ThrowIfNull(enviado);

        Result<JsonObject> resultado = projecao.Projetar(
            new VersaoPublicada(versaoBase.ProcessoSeletivoId, versaoBase.NumeroVersao, versaoBase.VigenteAPartirDe, versaoBase.ConfiguracaoCongelada));
        JsonObject daBase = resultado.Value ?? throw new InvalidOperationException(resultado.Error?.Message);
        new NormalizacaoDoDocumento(esquema.Forma).Normalizar(daBase);

        return DiferencasDoDocumento.Entre(daBase, enviado, esquema.Forma);
    }
}
