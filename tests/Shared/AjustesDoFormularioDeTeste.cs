namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// O papel que o formulário cumpre no teste: o nome que o teste dá ao formulário, e não uma classificação do domínio. O
/// processo guarda só o código e a obrigatoriedade, que o papel fornece.
/// </summary>
public enum PapelDoFormularioDeTeste
{
    [CodigoDeContrato("INSCRICAO", "Inscrição")]
    Inscricao = 1,

    [CodigoDeContrato("ISENCAO_TAXA", "Isenção da taxa")]
    IsencaoTaxa = 2,

    [CodigoDeContrato("HABILITACAO", "Habilitação")]
    Habilitacao = 3,
}

internal static class AjustesDoFormularioDeTeste
{
    internal static bool EhBasico(DadoColetado dado) => ConjuntoBasicoDaInscricao.Dados.Contains(dado.DadoCodigo);

    /// <summary>O dado básico que o teste declara vai para a seção reservada, na ordem do conjunto básico.</summary>
    internal static DadoColetado NaSecaoReservada(DadoColetado dado) =>
        string.Equals(dado.PaginaCodigo, ConjuntoBasicoDaInscricao.CodigoDaSecao, StringComparison.Ordinal)
            ? dado
            : DadoColetadoDeTeste.Como(dado)
                .NaOrdem(ConjuntoBasicoDaInscricao.Itens.Single(i => i.DadoCodigo == dado.DadoCodigo).Ordem.GetValueOrDefault())
                .NaSecao(ConjuntoBasicoDaInscricao.CodigoDaSecao)
                .Construir();

    internal static DadoColetado NaSecao(DadoColetado dado, int deslocamento) =>
        dado.PaginaCodigo is not null && deslocamento == 0
            ? dado
            : DadoColetadoDeTeste.Como(dado)
                .NaOrdem(dado.Ordem + deslocamento)
                .NaSecao(dado.PaginaCodigo ?? FormularioDeTeste.Secao)
                .Construir();

    internal static GrupoColetado Deslocar(GrupoColetado grupo, int deslocamento) =>
        deslocamento == 0
            ? grupo
            : GrupoColetadoDeTeste.Como(grupo).NaOrdem(grupo.Ordem + deslocamento).Construir();
}
