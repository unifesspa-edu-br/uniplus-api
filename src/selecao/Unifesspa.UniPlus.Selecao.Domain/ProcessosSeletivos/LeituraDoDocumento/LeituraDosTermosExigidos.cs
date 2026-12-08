namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um termo exigido lido do documento: o termo que a leitura adotou, ou <see langword="null"/> quando a recusou, com a posição dele na
/// lista enviada, o código dele no formulário e as recusas, no campo relativo ao termo e na forma do documento.
/// </summary>
internal sealed record TermoLido(TermoExigidoFormulario? Termo, int PosicaoNoDocumento, string? Codigo, IReadOnlyList<FieldError> Recusas);

/// <summary>
/// Lê um termo exigido pela fábrica do domínio: a versão pelo par código do termo e número, no cadastro citado, a forma, a exibição e a
/// obrigatoriedade, e a repetição do código no formulário. A posição na lista é a ordem do termo. A versão que o cadastro não tem é recusa
/// do termo, no campo do código do termo, sem repetir o que foi escrito.
/// </summary>
internal static class LeituraDosTermosExigidos
{
    private const string CampoDoTermo = "termoCodigo";

    private static readonly DomainError VersaoNaoEncontrada = new(
        TermoExigidoFormularioErrorCodes.VersaoNaoEncontrada, "A versão informada não existe no catálogo de termos, ou pertence a outro termo.");

    internal static TermoLido Ler(TermoNoDocumento termo, CadastrosCitadosNoDocumento cadastros, FormularioProcesso? formulario, FieldError? repeticao)
    {
        InteiroLido numero = NumeroDoDocumento.Inteiro(termo.VersaoNumero, "versaoNumero", VersaoNaoEncontrada);
        VersaoTermoEscolhida? versao = cadastros.VersaoDeTermo(termo.TermoCodigo, numero.Valor);
        ParteLida<PredicadoDnf> exibicao = CondicoesDoDocumento.Predicado(termo.Exibicao, "exibicao");
        (Obrigatoriedade? obrigatoriedade, IReadOnlyList<FieldError> daObrigatoriedade, _) =
            CondicoesDoDocumento.Obrigatoriedade(termo.Obrigatoriedade, "obrigatoriedade", TermoExigidoFormularioErrorCodes.ObrigatoriedadeInvalida);
        FieldError[] recusas = [.. DaVersao(numero, versao), .. FormaDoTermo.ValidarFormaBasica(termo.Codigo, termo.PosicaoNoDocumento + 1), .. exibicao.Recusas, .. daObrigatoriedade, .. new[] { repeticao }.OfType<FieldError>()];

        return recusas.Length == 0 && versao is not null && obrigatoriedade is not null
            ? Criar(termo, versao, exibicao.Valor, obrigatoriedade, formulario)
            : new(null, termo.PosicaoNoDocumento, termo.Codigo, recusas);
    }

    private static IEnumerable<FieldError> DaVersao(InteiroLido numero, VersaoTermoEscolhida? versao) =>
        numero.Ilegivel ? numero.Recusas : versao is null ? [new FieldError(CampoDoTermo, VersaoNaoEncontrada)] : [];

    private static TermoLido Criar(
        TermoNoDocumento termo, VersaoTermoEscolhida versao, PredicadoDnf? exibicao, Obrigatoriedade obrigatoriedade, FormularioProcesso? formulario)
    {
        Result<TermoExigidoFormulario> criado = TermoExigidoFormulario.Criar(termo.Codigo!, termo.PosicaoNoDocumento + 1, versao, exibicao, obrigatoriedade, formulario);

        return new(criado.IsSuccess ? criado.Value : null, termo.PosicaoNoDocumento, termo.Codigo, [.. criado.Errors]);
    }
}
