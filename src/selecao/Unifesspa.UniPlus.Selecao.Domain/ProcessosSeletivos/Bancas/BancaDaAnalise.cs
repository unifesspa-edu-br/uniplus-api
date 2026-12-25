namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que se precisa saber de uma banca da fase ou da etapa para dizer que análise ela faz.</summary>
/// <param name="Id">A banca que o edital declara ou que a unidade cadastrou ao lado dela.</param>
/// <param name="Tipo">O tipo que a banca copiou do cadastro.</param>
/// <param name="Categorias">Os códigos das categorias de documento, sem repetição e em ordem; vazio quando a banca atende todos os candidatos.</param>
/// <param name="Modalidades">As modalidades da convocação que a banca atende.</param>
/// <param name="Composicao">A composição que o edital exige da banca; nula quando ele não a declara.</param>
internal sealed record BancaDaAnalise(
    Guid Id, TipoDeBancaCopiado Tipo, IReadOnlyList<string> Categorias, FiltroDeModalidades Modalidades, ComposicaoDeclarada? Composicao)
{
    /// <summary>A chave da banca no edital; a que a unidade cadastrou repete a da origem. Nula quando não foi informada.</summary>
    internal ChaveLocal? Chave { get; init; }

    /// <summary>A sessão em que o edital declara que a banca recebe as pessoas; a cadastrada repete a da origem. Nula quando não há sessão.</summary>
    internal SessaoDaBanca? Sessao { get; init; }

    /// <summary>Como o edital declara que a banca é composta e delibera; a cadastrada repete a da origem. Nula quando ele não declara.</summary>
    internal RegraDeDeliberacao? RegraDeDeliberacao { get; init; }

    /// <summary>O que o edital declara que acontece com a pessoa ausente; a cadastrada repete a da origem. Nula quando ele não declara.</summary>
    internal ConsequenciaDoDescumprimento? ConsequenciaDaAusencia { get; init; }

    /// <summary>Se o edital impede quem avaliou de julgar o recurso; a cadastrada repete a da origem. Nulo quando ele não declara.</summary>
    internal bool? ImpedeQuemAvaliouDeJulgarORecurso { get; init; }

    /// <summary>Os itens de conferência que o edital declara para a banca; a cadastrada repete os da origem.</summary>
    internal IReadOnlyCollection<ItemDeConferencia> ItensDoEdital { get; init; } = [];

    /// <summary>Se o edital declara que a banca recebe as pessoas em sessão, presencial ou por videoconferência.</summary>
    internal bool TemSessao => Sessao is not null;

    /// <summary>
    /// Se as duas bancas, do mesmo tipo e das mesmas categorias, fazem a mesma análise. Sem modalidades declaradas não se sabe quem
    /// a banca atende, e ela só se junta às que a unidade cadastrou ao lado dela.
    /// </summary>
    internal bool FazAMesmaAnaliseQue(BancaDaAnalise outra) =>
        Id == outra.Id
        || AtendemOsMesmosCandidatos(
            (Chave, Modalidades), (outra.Chave, outra.Modalidades), Tipo.RecebeConvocados == outra.Tipo.RecebeConvocados);

    /// <summary>
    /// Se duas bancas atendem os mesmos candidatos: têm a mesma chave no edital, que a cadastrada pela unidade repete da origem, ou,
    /// quando as modalidades contam, a mesma competência nelas.
    /// </summary>
    internal static bool AtendemOsMesmosCandidatos(
        (ChaveLocal? Chave, FiltroDeModalidades Modalidades) uma,
        (ChaveLocal? Chave, FiltroDeModalidades Modalidades) outra,
        bool modalidadesContam = true) =>
        (uma.Chave is { } chave && chave == outra.Chave)
        || (modalidadesContam && uma.Modalidades.MesmaCompetencia(outra.Modalidades));
}
