namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A coleta que a leitura do documento entregou como declaração, a origem que liga cada formulário e cada cálculo adotado à posição em
/// que veio e guarda as partes que a leitura recusou, e os códigos do que ela recusou ou deixou de fora (formulário, dado, grupo, termo
/// e cálculo), para quem os cita não ganhar causa nova. O que o documento traz de errado não impede as outras partes: a leitura acumula.
/// </summary>
public sealed record ColetaLida(ColetaDeclarada Coleta, OrigemNoDocumento Origem, IReadOnlySet<string> CodigosRecusados)
{
    /// <summary>Lê o bloco contra os cadastros citados, lidos antes num instante único, e as fases que a leitura adotou ou recusou.</summary>
    internal static ColetaLida Ler(DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros, FasesLidas fases, IReadOnlySet<string>? dadosDeOutrosFormularios = null)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(cadastros);
        ArgumentNullException.ThrowIfNull(fases);

        RepeticoesNaColeta repeticoes = RepeticoesNaColeta.De(declaracoes.Formularios, declaracoes.CalculosDosDados, dadosDeOutrosFormularios);
        ContextoDaLeituraDaColeta contexto = new(cadastros, fases, CronogramaDoProcesso.Do(fases.Fases, fases.Origem), repeticoes);
        (FormularioLido[] formularios, RepeticoesNaColeta repeticoesDepois) = LerFormularios(declaracoes.Formularios, contexto);
        ParteLida<ReferenciaTemporalDados> referencia = ReferenciaTemporalLida.Ler(declaracoes.ReferenciaTemporal, fases);
        CalculoLido[] calculos = LeituraDosCalculosDosDados.Ler(declaracoes.CalculosDosDados, cadastros, repeticoesDepois);

        return new(
            Declarar(formularios, calculos, referencia.Valor, declaracoes.OpcoesDosDados),
            OrigemDaColeta(formularios, calculos, referencia, declaracoes.OpcoesDosDados),
            CodigosDoQueNaoFoiDeclarado(formularios, calculos));
    }

    private static OrigemNoDocumento OrigemDaColeta(
        FormularioLido[] formularios, CalculoLido[] calculos, ParteLida<ReferenciaTemporalDados> referencia, IReadOnlyList<OpcoesDoDadoNoDocumento> opcoes) =>
        OrigemNoDocumento.Reunir(
        [
            OrigemNoDocumento.SoComPartesRecusadas(PartesRecusadas(formularios, calculos, referencia, opcoes)),
            LeituraDasOpcoesDosDados.Origem(opcoes),
            OrigemNoDocumento.DasPartesNaoAdotadas(
                formularios.SelectMany(static formulario => formulario.CodigosDosGruposNaoDeclarados()),
                formularios.CodigosDosFormulariosNaoDeclarados(),
                DadosNaoDeclarados(formularios, calculos)),
            .. ListasDaColeta.Origens(formularios, calculos),
        ]);

    // Cada formulário adotado registra os códigos dos dados dele para o seguinte conferir a repetição, na ordem do documento.
    private static (FormularioLido[] Lidos, RepeticoesNaColeta Repeticoes) LerFormularios(IReadOnlyList<FormularioNoDocumento> formularios, ContextoDaLeituraDaColeta contexto)
    {
        List<FormularioLido> lidos = [];
        foreach (FormularioNoDocumento formulario in formularios)
        {
            (FormularioLido lido, contexto) = LeituraDeUmFormulario.Ler(formulario, contexto);
            lidos.Add(lido);
        }

        return ([.. lidos], contexto.Repeticoes);
    }

    private static ColetaDeclarada Declarar(FormularioLido[] formularios, CalculoLido[] calculos, ReferenciaTemporalDados? referencia, IReadOnlyList<OpcoesDoDadoNoDocumento> opcoes) =>
        ColetaDeclarada.ComOpcoesDosDados(
            OpcoesDeclaradas(formularios, opcoes),
            [.. formularios.SelectMany(static formulario => formulario.Campos())],
            [.. formularios.SelectMany(static formulario => formulario.Grupos())],
            [.. formularios.Select(static formulario => formulario.Formulario).OfType<Entities.FormularioProcesso>()],
            [.. formularios.SelectMany(static formulario => formulario.Termos())],
            [.. calculos.Select(static calculo => calculo.Configuracao).OfType<Entities.ConfiguracaoDerivacaoDado>()],
            referencia);

    private static OpcoesDoDado[] OpcoesDeclaradas(FormularioLido[] formularios, IReadOnlyList<OpcoesDoDadoNoDocumento> opcoes) =>
        opcoes.Count > 0 ? LeituraDasOpcoesDosDados.Declarar(opcoes) :
        [.. formularios.SelectMany(static formulario => formulario.Opcoes()).GroupBy(static opcao => opcao.DadoCodigo, StringComparer.Ordinal)
            .Select(static grupo => new OpcoesDoDado(grupo.Key, [.. grupo], null, null))];

    private static ParteRecusada[] PartesRecusadas(FormularioLido[] formularios, CalculoLido[] calculos, ParteLida<ReferenciaTemporalDados> referencia, IReadOnlyList<OpcoesDoDadoNoDocumento> opcoes) =>
    [
        .. PartesRecusadasDaColeta.DosFormularios(formularios),
        .. LeituraDasOpcoesDosDados.Recusas(opcoes),
        .. referencia.Recusas.Select(static recusa => ParteRecusada.DoBloco(ReferenciaTemporalLida.Campo, recusa)),
        .. PartesRecusadasDaColeta.DosCalculos(calculos),
    ];

    private static HashSet<string> CodigosDoQueNaoFoiDeclarado(FormularioLido[] formularios, CalculoLido[] calculos) =>
    [
        .. formularios.SelectMany(static formulario => formulario.CodigosNaoDeclarados()),
        .. CalculosNaoDeclarados(calculos),
    ];

    private static IEnumerable<DadoEnviadoSemAdocao> DadosNaoDeclarados(FormularioLido[] formularios, CalculoLido[] calculos) =>
    [
        .. formularios.SelectMany(static formulario => formulario.DadosNaoDeclarados()),
        .. CalculosNaoDeclarados(calculos).Select(static codigo => new DadoEnviadoSemAdocao(codigo, null, PodeSerDaInscricao: true)),
    ];

    private static IEnumerable<string> CalculosNaoDeclarados(CalculoLido[] calculos) =>
        calculos.Where(static calculo => calculo.Configuracao is null && !string.IsNullOrWhiteSpace(calculo.CodigoDoDado)).Select(static calculo => calculo.CodigoDoDado!);
}
