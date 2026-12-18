namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A avaliação da inscrição diante das opções de curso que ela escolhe. O formulário, os valores
/// admitidos e os documentos saem de uma avaliação só, sobre a união das distribuições das ofertas
/// escolhidas (<see cref="ContextoDaVersaoFixada.Configuracao"/>). As modalidades são por opção: cada
/// oferta tem a distribuição de vagas e as regras de aplicabilidade dela, então a 1ª e a 2ª opção são
/// avaliadas cada uma na sua, sobre as mesmas respostas — a elegibilidade do candidato é uma só.
/// </summary>
public static class AvaliacaoDaInscricaoPorOpcao
{
    public static Result<ResultadoDaAvaliacaoDaInscricao> Avaliar(ContextoDaVersaoFixada contexto, EntradaDaAvaliacaoDaInscricao entrada)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(entrada);
        (entrada, ModalidadesDeConcorrencia? segunda) = NasOpcoes(contexto, entrada);
        Result<ResultadoDaAvaliacaoDaInscricao> dasEscolhidas = AvaliacaoDaInscricao.Avaliar(contexto.Configuracao, entrada);
        if (segunda is null || dasEscolhidas.IsFailure) return dasEscolhidas;

        return Result<ResultadoDaAvaliacaoDaInscricao>.Success(dasEscolhidas.Value! with
        {
            Modalidades = AvaliacaoDaInscricao.AvaliarModalidades(contexto.ConfiguracaoDaPrimeiraOpcao, entrada),
            ModalidadesSegundaOpcao = segunda,
        });
    }

    /// <summary>
    /// Só o formulário diante das opções de curso, sem as regras de comprovação nem os documentos: os dados resolvidos sobre a
    /// união das ofertas, com a modalidade da 2ª opção entre eles, como a exigência de documento os lê.
    /// </summary>
    public static AvaliacaoFormulario AvaliarFormulario(ContextoDaVersaoFixada contexto, EntradaDaAvaliacaoDaInscricao entrada)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(entrada);
        return AvaliacaoDaInscricao.AvaliarFormulario(contexto.Configuracao, NasOpcoes(contexto, entrada).Entrada);
    }

    private static (EntradaDaAvaliacaoDaInscricao Entrada, ModalidadesDeConcorrencia? Segunda) NasOpcoes(
        ContextoDaVersaoFixada contexto, EntradaDaAvaliacaoDaInscricao entrada) =>
        ComAModalidadeDaSegundaOpcao(contexto, entrada with { Referencias = contexto.ReferenciasPorDado() });

    public static (EntradaDaAvaliacaoDaInscricao Entrada, ModalidadesDeConcorrencia? Segunda) ComAModalidadeDaSegundaOpcao(
        ContextoDaVersaoFixada contexto, EntradaDaAvaliacaoDaInscricao entrada)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(entrada);
        ModalidadesDeConcorrencia? segunda = contexto.ConfiguracaoDaSegundaOpcao is { } configuracao
            ? AvaliacaoDaInscricao.AvaliarModalidades(configuracao, entrada) : null;
        Dictionary<string, DadoResolvido> conhecidos = new(entrada.DadosConhecidos, StringComparer.Ordinal)
        {
            [AvaliacaoDaInscricao.DadoDaModalidadeDaSegundaOpcao] = segunda?.ComoDadoDasRegras() ?? DadoResolvido.NaoInformado(),
        };
        return (entrada with { DadosConhecidos = conhecidos }, segunda);
    }
}
