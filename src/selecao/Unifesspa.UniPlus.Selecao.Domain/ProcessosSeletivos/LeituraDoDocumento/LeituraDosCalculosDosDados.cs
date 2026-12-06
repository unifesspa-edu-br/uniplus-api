namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O cálculo de um dado lido do documento: a configuração que a leitura adotou, ou <see langword="null"/> quando a recusou, com a posição
/// dele na lista enviada, o código do dado calculado e as recusas, no campo relativo ao cálculo e na forma do documento.
/// </summary>
internal sealed record CalculoLido(ConfiguracaoDerivacaoDado? Configuracao, int PosicaoNoDocumento, string? CodigoDoDado, IReadOnlyList<FieldError> Recusas);

/// <summary>
/// Lê o cálculo de um dado pelas fábricas do domínio e acumula as recusas independentes: o dado calculado e os dados que as condições
/// citam precisam existir no catálogo (a recusa aponta o campo que cita, sem repetir o código escrito), as condições têm a forma da
/// tela, e a ordem de avaliação é a posição da regra na lista. O código repetido recusa a ocorrência depois da primeira.
/// </summary>
internal static class LeituraDosCalculosDosDados
{
    private const string CampoDoDado = "codigoDoDado";

    private static readonly DomainError DadoDesconhecido = new(
        ConfiguracaoDerivacaoDadoErrorCodes.DadoDesconhecido, "O dado do candidato calculado não existe no catálogo.");

    internal static CalculoLido[] Ler(IReadOnlyList<CalculoNoDocumento> calculos, CadastrosCitadosNoDocumento cadastros, RepeticoesNaColeta repeticoes) =>
        [.. calculos.Select(calculo => Ler(calculo, cadastros, repeticoes.Da(PartesRecusadasDaColeta.DoCalculo(calculo.PosicaoNoDocumento))))];

    private static CalculoLido Ler(CalculoNoDocumento calculo, CadastrosCitadosNoDocumento cadastros, FieldError? repeticao)
    {
        ParteLida<PredicadoDnf>[] quandos = [.. calculo.Regras.Select(static (regra, posicao) => CondicoesDoDocumento.Predicado(regra.Quando, PartesRecusadasDaColeta.DasCondicoesDaRegra(posicao)))];
        FieldError[] recusas =
        [
            .. Forma(calculo),
            .. Citacoes(calculo, cadastros),
            .. quandos.SelectMany(static quando => quando.Recusas),
            .. new[] { repeticao }.OfType<FieldError>(),
        ];

        return new(
            recusas.Length == 0 ? Criar(calculo, quandos) : null,
            calculo.PosicaoNoDocumento,
            calculo.CodigoDoDado,
            recusas);
    }

    private static IEnumerable<FieldError> Forma(CalculoNoDocumento calculo)
    {
        IEnumerable<FieldError> doCalculo = ConfiguracaoDerivacaoDado
            .ValidarFormaBasica(calculo.CodigoDoDado, [.. calculo.Regras.Select(static (regra, posicao) => ((int?)posicao, regra.Contribui))])
            .Select(static recusa => recusa.Field == "codigoDado" ? recusa with { Field = CampoDoDado } : recusa);
        IEnumerable<FieldError> dasRegras = calculo.Regras.SelectMany((regra, posicao) => RegraDerivacaoConfigurada
            .ValidarFormaBasica(posicao, regra.Contribui)
            .Select(recusa => recusa.NoCaminhoDoItem(PartesRecusadasDaColeta.DaRegraDoCalculo(posicao))));

        return doCalculo.Concat(dasRegras);
    }

    private static IEnumerable<FieldError> Citacoes(CalculoNoDocumento calculo, CadastrosCitadosNoDocumento cadastros)
    {
        FieldError[] doDado = !string.IsNullOrWhiteSpace(calculo.CodigoDoDado) && cadastros.DadoDoCandidato(calculo.CodigoDoDado) is null
            ? [new(CampoDoDado, DadoDesconhecido)]
            : [];
        IEnumerable<(string Caminho, string Codigo)> citados = calculo.Regras.SelectMany(static (regra, posicao) =>
            CondicoesDoDocumento.DadosCitados(regra.Quando, PartesRecusadasDaColeta.DasCondicoesDaRegra(posicao)));

        return [.. doDado, .. CondicoesDoDocumento.DadosInexistentes(citados, cadastros)];
    }

    private static ConfiguracaoDerivacaoDado? Criar(CalculoNoDocumento calculo, ParteLida<PredicadoDnf>[] quandos)
    {
        RegraDerivacaoConfigurada[] regras =
        [
            .. calculo.Regras.Select((regra, posicao) => RegraDerivacaoConfigurada.Criar(posicao, regra.Contribui, CondicoesDaRegra(quandos[posicao].Valor)).Value!),
        ];

        return ConfiguracaoDerivacaoDado.Criar(calculo.CodigoDoDado!, regras).Value;
    }

    private static CondicaoRegraDerivacao[] CondicoesDaRegra(PredicadoDnf? quando) =>
        quando is null
            ? []
            : [.. quando.Clausulas.SelectMany(static (clausula, indice) => clausula.Condicoes.Select(condicao =>
                CondicaoRegraDerivacao.Criar(indice, condicao.Dado, condicao.Operador, condicao.Valor).Value!))];
}
