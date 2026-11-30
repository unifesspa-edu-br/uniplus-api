namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A data a que os dados do candidato se referem, como o documento a declara: o tipo, a data e a fase pela chave. A leitura não decide
/// de que dado a data depende nem se ela é exigida; isso é da conferência. A fase vem das fases que a leitura adotou: a inexistente
/// recusa o campo da chave, sem repetir o texto digitado, e a que a leitura recusou corta a referência sem causa nova.
/// </summary>
internal static class ReferenciaTemporalLida
{
    internal const string Campo = "coleta.referenciaTemporalDosDados";
    private const string CampoDaFase = "faseChave";

    internal static ParteLida<ReferenciaTemporalFatos> Ler(ReferenciaTemporalNoDocumento? referencia, FasesLidas fases) =>
        Ler(referencia, fases, Campo);

    internal static ParteLida<ReferenciaTemporalFatos> Ler(ReferenciaTemporalNoDocumento? referencia, FasesLidas fases, string campo) =>
        referencia is null
            ? ParteLida<ReferenciaTemporalFatos>.Ausente
            : Conferir(referencia, referencia.FaseChave is { } chave ? ParteCitadaNoDocumento.De(chave, fases) : null, campo);

    private static ParteLida<ReferenciaTemporalFatos> Conferir(ReferenciaTemporalNoDocumento referencia, ParteCitadaNoDocumento? fase, string campo)
    {
        ParteLida<ReferenciaTemporalFatos> criada = Criada(referencia, fase?.Id ?? FaseSemJulgar(fase), campo);
        FieldError[] recusas =
        [
            .. fase is { Inexistente: true } ? [FaseInexistente(campo)] : Array.Empty<FieldError>(),
            .. criada.Recusas.Where(recusa => !RecusaDaFaseSemJulgar(recusa, fase, campo)),
        ];

        return (recusas.Length, fase) switch
        {
            ( > 0, _) => ParteLida<ReferenciaTemporalFatos>.Recusada(recusas),
            (_, { RecusadaNaLeitura: true }) => ParteLida<ReferenciaTemporalFatos>.CortadaSemCausa,
            _ => criada,
        };
    }

    // A fase sem julgamento já tem a causa dela; a incoerência dela com o tipo se confere quando a fase for corrigida.
    private static bool RecusaDaFaseSemJulgar(FieldError recusa, ParteCitadaNoDocumento? fase, string campo) =>
        fase is { Id: null } && recusa.Field == $"{campo}.{CampoDaFase}";

    // A fase que a leitura não adotou não tem identificador; um provisório deixa conferir o tipo e a data sem a recusa da fase, que não é desta conferência.
    private static Guid? FaseSemJulgar(ParteCitadaNoDocumento? fase) => fase is null ? null : Guid.CreateVersion7();

    private static ParteLida<ReferenciaTemporalFatos> Criada(ReferenciaTemporalNoDocumento referencia, Guid? faseId, string campo)
    {
        Result<ReferenciaTemporalFatos> criada = ReferenciaTemporalFatos.Criar(referencia.Tipo, EntradasDoItemNoDocumento.Data(referencia.Data), faseId);

        return criada.IsSuccess
            ? ParteLida<ReferenciaTemporalFatos>.Montada(criada.Value!)
            : ParteLida<ReferenciaTemporalFatos>.Recusada(criada.Errors.Select(recusa => NoCampoDoDocumento(recusa).NoCaminhoDoItem(campo)));
    }

    private static FieldError NoCampoDoDocumento(FieldError recusa) => recusa.Field == "faseId" ? recusa with { Field = CampoDaFase } : recusa;

    private static FieldError FaseInexistente(string campo) =>
        new($"{campo}.{CampoDaFase}", ReferenciaTemporalDosFatos.FaseQueAncoraForaDoCronograma());
}
