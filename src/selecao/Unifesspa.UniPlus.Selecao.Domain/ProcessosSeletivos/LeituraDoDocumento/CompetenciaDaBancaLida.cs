namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que o documento declara numa banca sobre as modalidades da convocação: as que a própria banca atende e os itens de
/// conferência, cada um com as modalidades a que se aplica. O que não foi declarado é nulo, e as recusas ficam na parte da banca.
/// </summary>
internal sealed record CompetenciaDaBancaLida(
    IReadOnlyList<ModalidadeDaConvocacaoCopiada>? Modalidades, IReadOnlyList<ItemDeConferencia>? Itens, IReadOnlyList<RecusaDaParte> Recusas)
{
    internal static CompetenciaDaBancaLida Ler(BancaNoDocumento banca, CadastrosCitadosNoDocumento cadastros, string lista, string citacao)
    {
        ValorLido<IReadOnlyList<ModalidadeDaConvocacaoCopiada>?> modalidades = LeituraDasModalidadesDaBanca.Ler(banca, cadastros, lista, citacao);
        ValorLido<IReadOnlyList<ItemDeConferencia>?> itens = LeituraDosItensDeConferencia.Ler(banca, cadastros, lista, citacao);

        return new(modalidades.Valor, itens.Valor, [.. modalidades.Recusas, .. itens.Recusas]);
    }

    internal void AplicarEm(BancaRequerida banca)
    {
        if (Modalidades is not null)
        {
            banca.DeclararModalidades(Modalidades);
        }

        banca.DeclararItensDeConferencia(Itens ?? []);
    }

    internal void AplicarEm(BancaDaEtapa banca)
    {
        if (Modalidades is not null)
        {
            banca.DeclararModalidades(Modalidades);
        }

        banca.DeclararItensDeConferencia(Itens ?? []);
    }
}
