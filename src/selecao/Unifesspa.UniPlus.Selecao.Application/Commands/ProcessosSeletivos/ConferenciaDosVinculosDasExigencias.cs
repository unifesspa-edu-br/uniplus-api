namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ProcessosSeletivos.Edicao;
using Domain.ProcessosSeletivos.Exigencias;
using Domain.ProcessosSeletivos.Referencias;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Confere no catálogo os dados e valores citados pelas exigências, uma recusa por campo do pedido que cita: a
/// condição do gatilho (o dado e o valor) e o dado que o documento comprova.
/// </summary>
internal static class ConferenciaDosVinculosDasExigencias
{
    /// <summary>
    /// As recusas de vínculo novo; sem os dados do catálogo, o pedido não cita dado nenhum. <paramref name="caminhosDasRegrasSemGrupo"/>
    /// traz o caminho de cada regra sem grupo no pedido.
    /// </summary>
    public static IReadOnlyList<FieldError> Conferir(
        ProcessoSeletivo processo, DadosDoGatilho? dados, IReadOnlyList<RegraDeComprovacao> regrasSemGrupo, IReadOnlyList<string> caminhosDasRegrasSemGrupo)
    {
        if (dados is null)
        {
            return [];
        }

        List<RegraDeComprovacao> regras = [.. regrasSemGrupo.SelectMany(static regra => regra.EnumerarRegraEItens())];
        IReadOnlyList<string> caminhos = CaminhosDasExigencias.DosDocumentos(regras, CaminhosDasExigencias.DasRegras(regrasSemGrupo, caminhosDasRegrasSemGrupo));
        IEnumerable<DocumentoExigido> documentos = regras.Select(static regra => regra.DocumentoExigido).OfType<DocumentoExigido>();
        return ConferenciaDeVinculoNovo.ConferirNosCampos(
            dados.Catalogo,
            VinculosExistentes(processo),
            [.. documentos.SelectMany((documento, posicao) => CamposDoDocumento(documento, caminhos[posicao]))]);
    }

    private static IEnumerable<VinculosDoCampo> CamposDoDocumento(DocumentoExigido documento, string caminho)
    {
        string condicoes = $"{caminho}.{AplicabilidadeDaExigenciaInput.CaminhoDasCondicoes}";
        IEnumerable<VinculosDoCampo> condicionais = documento.CondicoesNaOrdemRecebida.SelectMany((condicao, posicao) => new[]
        {
            new VinculosDoCampo($"{condicoes}[{posicao}].{CondicaoGatilhoInput.CaminhoDoDado}", VinculosDeDados.De([condicao.Dado], [])),
            new VinculosDoCampo($"{condicoes}[{posicao}].{CondicaoGatilhoInput.CaminhoDoValor}", SoOValor(condicao)),
        });
        IEnumerable<VinculosDoCampo> comprovados = documento.DadosComprovados.Select((dado, posicao) =>
            new VinculosDoCampo($"{caminho}.{ItemDocumentoExigidoInput.CaminhoDosDadosComprovados}[{posicao}]", VinculosDeDados.De([dado], [])));
        return [.. condicionais, .. comprovados];
    }

    // O dado da condição é conferido no campo dele; no campo do valor só o valor comparado.
    private static VinculosDeDados SoOValor(CondicaoGatilho condicao) =>
        VinculosDeDados.De([], [(condicao.Dado, condicao.Valor)]) with { Dados = new HashSet<string>(StringComparer.Ordinal) };

    private static VinculosDeDados VinculosExistentes(ProcessoSeletivo processo)
    {
        VinculosDeDados vivos = ReferenciasVivas.Vinculos(processo.Declaracao());
        IEnumerable<string> comprovados = processo.DocumentosExigidos.SelectMany(static d => d.DadosComprovados);
        return vivos with { Dados = new HashSet<string>(vivos.Dados.Concat(comprovados), StringComparer.Ordinal) };
    }
}
