namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using CampoDoMembro = (string DadoCodigo, bool TemExibicao, Unifesspa.UniPlus.Regras.Formularios.Obrigatoriedade Obrigatoriedade, System.Collections.Generic.IReadOnlyList<Unifesspa.UniPlus.Regras.Formularios.RestricaoValor> Restricoes);

/// <summary>
/// Um grupo repetível lido do documento: o grupo que a leitura adotou, ou <see langword="null"/> quando a recusou, com a posição
/// dele na lista enviada, o código, os campos lidos e as recusas, no campo relativo ao grupo e na forma do documento. As recusas dos campos
/// saem no caminho do campo (<c>subitens[0].codigoDoDado</c>) depois das do próprio grupo.
/// </summary>
internal sealed record GrupoLido(GrupoColetado? Grupo, int PosicaoNoDocumento, string? Codigo, IReadOnlyList<FieldError> Recusas, IReadOnlyList<ItemLido> Campos);

/// <summary>
/// Lê um grupo repetível pela fábrica do domínio: as ocorrências, a exibição e a obrigatoriedade, a forma do grupo e a identificação do
/// candidato como membro, e os campos, lidos como os itens. O grupo só é montado quando nada dele nem dos campos foi recusado, e a leitura
/// nunca provoca a exceção da fábrica: os campos de um grupo vêm todos do mesmo formulário, o do grupo.
/// </summary>
internal static class LeituraDosGruposColetados
{
    private static readonly DomainError ErroDaOrdemDoCampo = new(
        ItemFormularioErrorCodes.OrdemInvalida, "A ordem do item precisa ser um número inteiro que cabe no campo.");

    internal static GrupoLido Ler(
        GrupoNoDocumento grupo, CadastrosCitadosNoDocumento cadastros, FormularioProcesso? formulario, RepeticoesNaColeta repeticoes, string caminho)
    {
        ItemLido[] campos =
        [
            .. grupo.Subitens.Select(campo => LeituraDosItensColetados.Ler(campo, cadastros, formulario, repeticoes.Da($"{caminho}.subitens[{campo.PosicaoNoDocumento}]"))),
        ];
        InteirosDoGrupo inteiros = InteirosDoGrupo.Ler(grupo);
        OcorrenciasLidasDoGrupo ocorrencias = OcorrenciasLidasDoGrupo.Ler(new(inteiros.Minimo.ParaConferir(0), grupo.IncluiCandidato, inteiros.Maximo.Valor));
        RegrasDoGrupoLidas regras = RegrasDoGrupoLidas.Ler(grupo);
        FieldError[] recusas = [.. inteiros.Recusas, .. RecusasDoGrupo(grupo, ocorrencias, regras, campos), .. new[] { repeticoes.Da(caminho) }.OfType<FieldError>()];

        return recusas.Length == 0 && ocorrencias.Declaradas is { } declaradas && regras.Obrigatoriedade is { } obrigatoriedade && campos.Length > 0
            ? Criar(grupo, (declaradas, inteiros.Ordem.Valor), new(regras.Exibicao, obrigatoriedade), campos)
            : new(null, grupo.PosicaoNoDocumento, grupo.Codigo, recusas, campos);
    }

    private static IEnumerable<FieldError> RecusasDoGrupo(GrupoNoDocumento grupo, OcorrenciasLidasDoGrupo ocorrencias, RegrasDoGrupoLidas regras, ItemLido[] campos) =>
    [
        .. NomesNoDocumento.DoDocumento(ocorrencias.Recusas),
        .. regras.Recusas,
        .. NomesNoDocumento.DoDocumento(FormaDoGrupo(grupo, ocorrencias, regras, campos)),
        .. campos.SelectMany(static campo => campo.Recusas.Select(recusa => recusa.NoCaminhoDoItem($"subitens[{campo.PosicaoNoDocumento}]"))),
    ];

    private static GrupoLido Criar(GrupoNoDocumento grupo, (OcorrenciasDoGrupo Ocorrencias, int? Ordem) declarado, ExibicaoEObrigatoriedade regras, ItemLido[] campos)
    {
        (OcorrenciasDoGrupo ocorrencias, int? ordem) = declarado;
        Result<GrupoColetado> criado = GrupoColetado.Criar(
            grupo.Codigo!, ordem, grupo.PaginaCodigo, grupo.Rotulo ?? string.Empty, ocorrencias, regras, [.. campos.Select(static campo => campo.Item!)]);

        return new(criado.IsSuccess ? criado.Value : null, grupo.PosicaoNoDocumento, grupo.Codigo, [.. NomesNoDocumento.DoDocumento(criado.Errors)], campos);
    }

    // A forma que a fábrica confere, pela mesma leitura da tela: o campo que a leitura recusou não é conferido outra vez, e só se acusa o que falta ao grupo.
    private static List<FieldError> FormaDoGrupo(GrupoNoDocumento grupo, OcorrenciasLidasDoGrupo ocorrencias, RegrasDoGrupoLidas regras, ItemLido[] campos) =>
        FormaDoGrupoNaEntrada.Conferir(Entrada(grupo, InteirosDoGrupo.Ler(grupo)), ocorrencias, regras.ExibicaoParaAForma,
            ExibicaoEObrigatoriedade.ObrigatoriedadeParaAForma(regras.Obrigatoriedade, regras.PredicadoDaObrigatoriedade), [.. campos.Select(CampoDoMembroLido)]);

    private static CampoDoMembro? CampoDoMembroLido(ItemLido campo) =>
        campo.Regras.Montadas is { } regras && campo.CodigoDoDado is { } codigo
            ? (codigo, regras.Exibicao is not null, regras.Obrigatoriedade, regras.Restricoes)
            : null;

    private static GrupoColetadoInput Entrada(GrupoNoDocumento grupo, InteirosDoGrupo inteiros) =>
        new(
            grupo.Codigo ?? string.Empty,
            inteiros.Ordem.ParaConferir(0),
            grupo.Rotulo ?? string.Empty,
            new(inteiros.Minimo.ParaConferir(0), grupo.IncluiCandidato, inteiros.Maximo.Valor),
            null,
            [.. grupo.Subitens.Select(static campo => new DadoColetadoInput(
                campo.CodigoDoDado ?? string.Empty, NumeroDoDocumento.Inteiro(campo.Ordem, "ordem", ErroDaOrdemDoCampo).ParaConferir(0), null, new(null, null, null, EntradasDoItemNoDocumento.Impedimento(campo.Impedimento)), campo.PaginaCodigo))],
            grupo.PaginaCodigo);
}

/// <summary>A exibição e a obrigatoriedade do grupo como o documento as escreve; a parte recusada fica nula, e as recusas saem no campo do grupo.</summary>
internal sealed record RegrasDoGrupoLidas(PredicadoDnf? Exibicao, Obrigatoriedade? Obrigatoriedade, IReadOnlyList<FieldError> Recusas,
    PredicadoDnf? ExibicaoParaAForma, PredicadoDnf? PredicadoDaObrigatoriedade)
{
    internal static RegrasDoGrupoLidas Ler(GrupoNoDocumento grupo)
    {
        ParteLida<PredicadoDnf> exibicao = CondicoesDoDocumento.Predicado(grupo.Exibicao, "exibicao");
        (Obrigatoriedade? obrigatoriedade, IReadOnlyList<FieldError> daObrigatoriedade, PredicadoDnf? predicado) =
            CondicoesDoDocumento.Obrigatoriedade(grupo.Obrigatoriedade, "obrigatoriedade", DadoColetadoErrorCodes.ObrigatoriedadeInvalida);

        return new(exibicao.Valor, obrigatoriedade, [.. exibicao.Recusas, .. daObrigatoriedade], exibicao.ParaConferencia, predicado);
    }
}

/// <summary>A ordem, o mínimo e o máximo do grupo, lidos do texto do documento; o ilegível é recusado no campo dele.</summary>
internal sealed record InteirosDoGrupo(InteiroLido Ordem, InteiroLido Minimo, InteiroLido Maximo)
{
    private static readonly DomainError OrdemInvalida = new(
        GrupoFormularioErrorCodes.OrdemInvalida, "A ordem do grupo precisa ser um número inteiro que cabe no campo.");

    private static readonly DomainError ContagemInvalida = new(
        GrupoFormularioErrorCodes.ContagemIncoerente, "O mínimo e o máximo de ocorrências do grupo precisam ser números inteiros que cabem no campo.");

    internal IEnumerable<FieldError> Recusas => [.. Ordem.Recusas, .. Minimo.Recusas, .. Maximo.Recusas];

    internal static InteirosDoGrupo Ler(GrupoNoDocumento grupo) =>
        new(
            NumeroDoDocumento.Inteiro(grupo.Ordem, "ordem", OrdemInvalida),
            NumeroDoDocumento.Inteiro(grupo.Minimo, "minimo", ContagemInvalida),
            NumeroDoDocumento.Inteiro(grupo.Maximo, "maximo", ContagemInvalida));
}
