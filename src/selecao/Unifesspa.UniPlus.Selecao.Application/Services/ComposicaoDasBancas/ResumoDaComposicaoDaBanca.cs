namespace Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;

/// <summary>Quantas pessoas a banca tem e em que situação, sem identificar ninguém.</summary>
public sealed record ResumoDaComposicaoDaBanca(
    bool TemDesignacaoRegistradaVigenteOuFutura, bool TemRascunho, int TitularesVigentes, int SuplentesVigentes);
