namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Valida a definição nova no agregado e a confere contra o que cita o dado (ADR-0136); só então
/// grava (<see cref="AlteracaoConferidaDoDado"/>).
/// </summary>
public static class AlterarDefinicaoDoDadoCandidatoCommandHandler
{
    public static Task<Result> Handle(
        AlterarDefinicaoDoDadoCandidatoCommand command,
        AlteracaoConferidaDoDado alteracoes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(alteracoes);

        DefinicaoDoDado definicao = Ler(command.Definicao);

        return alteracoes.AplicarAsync(command.Id, DadoCandidato.RecusasDaDefinicaoQueNaoDependemDoDado(definicao), (dado, catalogo) => dado.AlterarDefinicao(definicao, catalogo), cancellationToken);
    }

    private static DefinicaoDoDado Ler(DefinicaoDoDadoInput entrada) =>
        new(
            CodigoInformado<TipoDoDado>.Ler(entrada.Dominio),
            CodigoInformado<QuantidadeDeValores>.Ler(entrada.Cardinalidade),
            CodigoInformado<FonteValoresDado>.Ler(entrada.FonteValores),
            CodigoInformado<FormatoTexto>.Ler(entrada.Formato),
            entrada.PontoResolucao,
            CodigoInformado<EscopoDado>.Ler(entrada.Escopo),
            CodigoInformado<ClassificacaoDeProtecao>.Ler(entrada.ClassificacaoProtecao),
            entrada.FinalidadeTratamento,
            CodigoInformado<HipoteseLegalTratamento>.Ler(entrada.HipoteseLegal));
}
