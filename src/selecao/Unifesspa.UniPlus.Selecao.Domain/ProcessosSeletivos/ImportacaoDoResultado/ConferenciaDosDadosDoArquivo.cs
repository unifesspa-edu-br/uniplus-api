namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ImportacaoDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>
/// O dado que um relatório do processo declara no arquivo, em coluna obrigatória ou opcional, e o dado básico de que ele declara algum dado têm a importação como produtora, e nenhum campo de
/// formulário o coleta (UNI-REQ-0144). A única exceção é o dado básico (UNI-REQ-0151) que algum relatório
/// considerado não traz inteiro: o formulário obrigatório da primeira fase depois da importação o coleta de
/// quem não o recebeu; em outro formulário ou em outra fase, é recusado. Sem a primeira fase declarada, a
/// exceção não é avaliada, e a recusa que orienta é a da primeira fase por declarar. O dado que nenhum
/// relatório declara não conflita com campo algum. A recusa aponta o campo do formulário pela posição, sem repetir o dado.
/// </summary>
public static class ConferenciaDosDadosDoArquivo
{
    public static IReadOnlyList<FieldError> Conferir(
        IReadOnlyList<ColetaDoFormulario> coletas,
        RelatoriosConsiderados relatorios,
        ProcessoDosFormularios processo,
        CatalogoDosDadosCitados catalogo,
        OrigemNoDocumento origem)
    {
        ArgumentNullException.ThrowIfNull(coletas);
        ArgumentNullException.ThrowIfNull(relatorios);
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(origem);

        IReadOnlySet<string> aComplementar = relatorios.DadosBasicosAComplementar(ConjuntoBasicoDaInscricao.Dados, catalogo.PresencasNaImportacao);
        return [.. origem.NaOrdemDeOrigem("formularios", coletas.Count)
            .SelectMany(posicao => RecusasDoFormulario(coletas[posicao], posicao, relatorios, processo, catalogo, aComplementar))];
    }

    // Uma causa por campo que coleta o dado: o campo aponta o item ou o campo de grupo do formulário, e o dado fica na origem da causa.
    private static IEnumerable<FieldError> RecusasDoFormulario(
        ColetaDoFormulario coleta,
        int posicao,
        RelatoriosConsiderados relatorios,
        ProcessoDosFormularios processo,
        CatalogoDosDadosCitados catalogo,
        IReadOnlySet<string> aComplementar) =>
        coleta.CamposComCaminho
            .Where(campo => VemNoArquivo(campo.CodigoDoDado, relatorios, catalogo))
            .Select(campo => (campo, codigo: CodigoDaRecusa(coleta, campo.CodigoDoDado, aComplementar, processo)))
            .Where(static recusa => recusa.codigo is not null)
            .Select(recusa => new FieldError(
                $"formularios[{posicao}].{recusa.campo.Caminho}",
                new DomainError(recusa.codigo!, MensagemDa(recusa.codigo!)),
                Origem: recusa.campo.CodigoDoDado));

    /// <summary>O dado vem no arquivo quando algum relatório o declara ou declara outro dado do mesmo dado básico, que vale inteiro.</summary>
    private static bool VemNoArquivo(string dado, RelatoriosConsiderados relatorios, CatalogoDosDadosCitados catalogo) =>
        (catalogo.PresencasNaImportacao.FirstOrDefault(presenca => presenca.DadosDoDadoBasico.Contains(dado))?.DadosDoDadoBasico ?? new HashSet<string> { dado })
            .Any(relatorios.Declara);

    private static string? CodigoDaRecusa(ColetaDoFormulario coleta, string dado, IReadOnlySet<string> aComplementar, ProcessoDosFormularios processo)
    {
        if (!aComplementar.Contains(dado))
        {
            return ImportacaoDoResultadoErrorCodes.DadoColetadoPorFormulario;
        }

        return processo.PrimeiraFaseDepoisDaImportacaoId is null || EhOObrigatorioDaPrimeiraFase(coleta, processo)
            ? null
            : ImportacaoDoResultadoErrorCodes.DadoBasicoComplementarForaDaPrimeiraFase;
    }

    private static bool EhOObrigatorioDaPrimeiraFase(ColetaDoFormulario coleta, ProcessoDosFormularios processo) =>
        coleta.Formulario.Obrigatorio && coleta.Formulario.FaseId == processo.PrimeiraFaseDepoisDaImportacaoId;

    private static string MensagemDa(string codigo) =>
        codigo == ImportacaoDoResultadoErrorCodes.DadoColetadoPorFormulario
            ? "O dado vem no arquivo da importação e não é coletado por campo de formulário."
            : "O dado básico que o arquivo não traz inteiro só é coletado pelo formulário obrigatório da primeira fase depois da importação.";
}
