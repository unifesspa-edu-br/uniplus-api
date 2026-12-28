namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Text.Json;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.ProcessosSeletivos.Formularios;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O veredito de submissão: diferente da validação estrutural do rascunho
/// (<c>SalvarInscricaoCommandHandler</c>), aqui a ausência de resposta a um item visível e
/// obrigatório, um impedimento verdadeiro, um grupo fora do mínimo/máximo ou sem o candidato, e um
/// termo obrigatório sem aceite TODOS recusam a submissão — nada disso é tolerado no rascunho.
/// O aceite de outra versão ou com outro hash tem recusa própria no domínio (<c>PreenchimentoDoCandidato</c>)
/// e não é repetido aqui como termo não aceito.
/// </summary>
/// <remarks>
/// Recebe a avaliação já pronta: a da definição inteira da versão fixada, feita pela
/// <see cref="AvaliacaoDaInscricao"/> com as páginas avaliadas concluídas, e restrita aos formulários
/// conferidos por <see cref="AvaliacaoDaInscricao.DosFormulariosAvaliados"/>. Quem chama passa só essa parte: um
/// item ou termo obrigatório de outro formulário, como o da isenção na inscrição, não é pendência deste envio. Com as
/// páginas concluídas, a submissão é o candidato declarando que terminou: um campo opcional sem
/// resposta deixa de ser pendência (<see cref="EstadoDado.Indeterminado"/>) e passa a
/// <see cref="EstadoDado.NaoInformado"/>, que não pesa; só o obrigatório sem resposta permanece
/// indeterminado.
/// </remarks>
public static class VeredictoDeSubmissao
{
    /// <param name="diaDoEnvio">O dia do envio com que a avaliação foi feita, de que a recusa da faixa de data diz os limites.</param>
    public static IReadOnlyList<FieldError> Avaliar(
        AvaliacaoFormulario avaliacao,
        IReadOnlyDictionary<TermoNoFormulario, TermoAdmitido> termosExigidos,
        IReadOnlyList<AceiteDeTermo> aceites,
        DateOnly diaDoEnvio) =>
        [.. AvaliarDistinguindoOGeo(avaliacao, termosExigidos, aceites, diaDoEnvio, geo: null).Select(static r => r.Recusa)];

    /// <summary>
    /// O mesmo veredito, dizendo de cada recusa se ela só existe porque o Geo fora do ar deixou um derivado de residência
    /// indeterminado: com o Geo de volta, a recusa pode deixar de valer, e por isso não orienta o candidato.
    /// </summary>
    /// <param name="geo">O que o Geo deixou indeterminado; nulo quando o Geo respondeu, e então nenhuma recusa depende dele.</param>
    public static IReadOnlyList<RecusaDaSubmissao> AvaliarDistinguindoOGeo(
        AvaliacaoFormulario avaliacao,
        IReadOnlyDictionary<TermoNoFormulario, TermoAdmitido> termosExigidos,
        IReadOnlyList<AceiteDeTermo> aceites,
        DateOnly diaDoEnvio,
        DependenciaDoGeo? geo)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(termosExigidos);
        ArgumentNullException.ThrowIfNull(aceites);

        ClassificadorDoGeo classificador = new(geo);
        return [.. ProblemasDosItens(avaliacao.Itens, avaliacao.Dados, caminho: null, diaDoEnvio, classificador),
            .. RecusasDosGrupos(avaliacao.Grupos, diaDoEnvio, classificador),
            .. RecusasDosTermos(avaliacao.Termos, termosExigidos, aceites)];
    }

    private static IEnumerable<RecusaDaSubmissao> RecusasDosGrupos(
        IReadOnlyList<AvaliacaoGrupo> grupos, DateOnly diaDoEnvio, ClassificadorDoGeo classificador)
    {
        foreach (AvaliacaoGrupo grupo in grupos)
        {
            if (grupo.Visivel != Ternario.Verdadeiro)
                continue;
            foreach (RecusaDaSubmissao recusa in RecusasDoGrupo(grupo, classificador))
            {
                yield return recusa;
            }
            foreach (RecusaDaSubmissao recusa in RecusasDasOcorrencias(grupo, diaDoEnvio, classificador))
            {
                yield return recusa;
            }
        }
    }

    private static IEnumerable<RecusaDaSubmissao> RecusasDoGrupo(AvaliacaoGrupo grupo, ClassificadorDoGeo classificador)
    {
        if (!grupo.ContagemValida)
            yield return new RecusaDaSubmissao(
                Recusa(grupo.Codigo, InscricaoErrorCodes.GrupoContagemInvalida, "O número de ocorrências do grupo não respeita o mínimo ou o máximo exigido."),
                classificador.ContagemAbaixoDoMinimo(grupo));
        if (!grupo.OcorrenciaDoCandidatoValida)
            yield return Independente(Recusa(grupo.Codigo, InscricaoErrorCodes.GrupoCandidatoAusente, "O grupo inclui o candidato, mas nenhuma ocorrência o representa."));
        if (grupo.Obrigatorio == Ternario.Verdadeiro && grupo.Estado == EstadoDado.Indeterminado)
            yield return Independente(Recusa(grupo.Codigo, InscricaoErrorCodes.ItemObrigatorioAusente, MensagemDoGrupoIncompleto(grupo)));
    }

    private static string MensagemDoGrupoIncompleto(AvaliacaoGrupo grupo) => grupo.Ocorrencias.Count == 0
        ? $"O grupo '{grupo.Codigo}' é obrigatório e ainda não tem ninguém informado."
        : grupo.Ocorrencias.Any(static ocorrencia => ocorrencia.Estado != EstadoDado.Resolvido)
            ? $"Há pessoa com informação pendente no grupo '{grupo.Codigo}'."
            : $"O grupo '{grupo.Codigo}' é obrigatório e está incompleto.";

    private static IEnumerable<RecusaDaSubmissao> RecusasDasOcorrencias(
        AvaliacaoGrupo grupo, DateOnly diaDoEnvio, ClassificadorDoGeo classificador)
    {
        foreach (AvaliacaoOcorrencia ocorrencia in grupo.Ocorrencias)
        {
            foreach (RecusaDaSubmissao recusa in ProblemasDosItens(ocorrencia.Itens, ocorrencia.Dados, $"{grupo.Codigo}.{ocorrencia.Id}", diaDoEnvio, classificador))
            {
                yield return recusa;
            }
        }
    }

    private static IEnumerable<RecusaDaSubmissao> RecusasDosTermos(
        IReadOnlyList<AvaliacaoTermo> termos, IReadOnlyDictionary<TermoNoFormulario, TermoAdmitido> termosExigidos, IReadOnlyList<AceiteDeTermo> aceites)
    {
        foreach (AvaliacaoTermo termo in termos)
        {
            if (termo.Visivel != Ternario.Verdadeiro || termo.Obrigatorio != Ternario.Verdadeiro)
                continue;
            TermoNoFormulario? exigido = TermoExigidoDaAvaliacao(termo, termosExigidos.Keys);
            if (exigido is null || !TemAceiteDoTermo(exigido, aceites))
            {
                yield return Independente(RecusaDoTermo(termo, exigido is null ? null : termosExigidos[exigido].Nome));
            }
        }
    }

    /// <summary>
    /// O campo é o código da avaliação, prefixado pelo formulário: o mesmo código de termo pode ser exigido em mais
    /// de um formulário, e cada um é uma recusa própria.
    /// </summary>
    private static FieldError RecusaDoTermo(AvaliacaoTermo termo, string? nome) => Recusa(termo.Codigo, InscricaoErrorCodes.TermoNaoAceito,
        nome is null ? "Um termo obrigatório do formulário não foi aceito." : $"O termo «{nome}» é obrigatório e não foi aceito.");

    /// <summary>
    /// A avaliação usa o código prefixado pelo formulário (<see cref="DefinicaoDoProcesso.CodigoDoTermo"/>),
    /// o mesmo que a apresentação do formulário expõe; os termos exigidos e os aceites citam o formulário e o
    /// código sem prefixo, que é o que o candidato conhece e envia.
    /// </summary>
    private static TermoNoFormulario? TermoExigidoDaAvaliacao(AvaliacaoTermo termo, IEnumerable<TermoNoFormulario> termosExigidos) =>
        termosExigidos.FirstOrDefault(t =>
            CodigoDoFormulario.Criar(t.FormularioCodigo) is { IsSuccess: true } formulario
            && string.Equals(DefinicaoDoProcesso.CodigoDoTermo(formulario.Value!, t.Codigo), termo.Codigo, StringComparison.Ordinal));

    private static bool TemAceiteDoTermo(TermoNoFormulario exigido, IReadOnlyList<AceiteDeTermo> aceites) =>
        aceites.Any(a =>
            string.Equals(a.FormularioCodigo, exigido.FormularioCodigo, StringComparison.Ordinal) && string.Equals(a.Codigo, exigido.Codigo, StringComparison.Ordinal));

    private static IEnumerable<RecusaDaSubmissao> ProblemasDosItens(
        IReadOnlyList<AvaliacaoItem> itens, IReadOnlyDictionary<string, DadoResolvido> dados, string? caminho, DateOnly diaDoEnvio, ClassificadorDoGeo classificador)
    {
        foreach (AvaliacaoItem item in itens)
        {
            if (item.Visivel != Ternario.Verdadeiro)
                continue;
            string campo = caminho is null ? item.DadoCodigo : $"{caminho}.{item.DadoCodigo}";
            foreach (RecusaDaSubmissao recusa in RecusasDoItem(item, campo, dados, diaDoEnvio, classificador))
            {
                yield return recusa;
            }
        }
    }

    private static IEnumerable<RecusaDaSubmissao> RecusasDoItem(
        AvaliacaoItem item, string campo, IReadOnlyDictionary<string, DadoResolvido> dados, DateOnly diaDoEnvio, ClassificadorDoGeo classificador)
    {
        if (item.Impedido == Ternario.Verdadeiro)
            yield return Independente(Recusa(campo, InscricaoErrorCodes.Impedimento, $"A resposta de '{item.DadoCodigo}' impede o envio."));
        if (item.RestricoesVioladas.Count > 0)
            yield return new RecusaDaSubmissao(RecusaDaResposta.De(campo, item, diaDoEnvio), classificador.RestricaoViolada(item));
        // A resposta que viola uma restrição foi dada: não se acrescenta que o campo está sem resposta.
        if (item.RestricoesVioladas.Count == 0
            && dados.TryGetValue(item.DadoCodigo, out DadoResolvido? resolvido) && resolvido.Estado == EstadoDado.Indeterminado)
            yield return new RecusaDaSubmissao(
                Recusa(campo, InscricaoErrorCodes.ItemObrigatorioAusente, $"O item '{item.DadoCodigo}' é obrigatório e está sem resposta."),
                classificador.ItemObrigatorioAusente(item, campo));
    }

    private static RecusaDaSubmissao Independente(FieldError recusa) => new(recusa, DependeDoGeo: false);

    /// <summary>
    /// Diz quais recusas dependem do Geo: só as que a falta dele pode ter causado, por deixar indeterminado um derivado de
    /// residência de que a regra depende. Sem a dependência do Geo, nenhuma recusa depende dele.
    /// </summary>
    private sealed class ClassificadorDoGeo(DependenciaDoGeo? geo)
    {
        private readonly Dictionary<string, DefinicaoItem> _itens = geo is null
            ? []
            : geo.Definicao.Paginas
                .SelectMany(static e => e.Itens.Concat(e.Grupos.SelectMany(static g => g.Subitens)))
                .ToDictionary(static i => i.DadoCodigo, StringComparer.Ordinal);

        private readonly Dictionary<string, DefinicaoGrupo> _grupos = geo is null
            ? []
            : geo.Definicao.Paginas.SelectMany(static e => e.Grupos).ToDictionary(static g => g.Codigo, StringComparer.Ordinal);

        /// <summary>
        /// A obrigatoriedade saiu indeterminada, ou o campo foi respondido e uma restrição dele cita o derivado indeterminado, o
        /// que o deixou sem resposta que valha. O campo obrigatório em definitivo e sem resposta não depende do Geo.
        /// </summary>
        public bool ItemObrigatorioAusente(AvaliacaoItem item, string campo) =>
            geo is not null
            && (item.Obrigatorio == Ternario.Indeterminado
                || (geo.CamposRespondidos.Contains(campo)
                    && _itens.TryGetValue(item.DadoCodigo, out DefinicaoItem? definicao)
                    && definicao.Restricoes.Any(CitaDerivadoIndeterminado)));

        public bool RestricaoViolada(AvaliacaoItem item) => geo is not null && item.RestricoesVioladas.Any(CitaDerivadoIndeterminado);

        /// <summary>A contagem abaixo do mínimo, em grupo cuja obrigatoriedade saiu indeterminada; a acima do máximo não depende do Geo.</summary>
        public bool ContagemAbaixoDoMinimo(AvaliacaoGrupo grupo) =>
            geo is not null
            && grupo.Obrigatorio == Ternario.Indeterminado
            && _grupos.TryGetValue(grupo.Codigo, out DefinicaoGrupo? definicao)
            && grupo.Ocorrencias.Count < definicao.Minimo;

        private bool CitaDerivadoIndeterminado(RestricaoValor restricao) =>
            restricao.DadosCitados.Any(geo!.DerivadosIndeterminados.Contains);
    }

    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}

/// <summary>Uma recusa do veredito e se ela só existe por causa do Geo fora do ar (<see cref="DependenciaDoGeo"/>).</summary>
public readonly record struct RecusaDaSubmissao(FieldError Recusa, bool DependeDoGeo);

/// <summary>
/// O que o Geo fora do ar deixou indeterminado na avaliação: a definição do formulário, para saber o que cada regra cita, e os
/// derivados de residência que ficaram indeterminados por causa dele e os campos que o candidato respondeu, pelo caminho
/// (<c>DADO</c> ou <c>GRUPO.ocorrencia.DADO</c>).
/// </summary>
public sealed record DependenciaDoGeo(DefinicaoFormulario Definicao, IReadOnlySet<string> DerivadosIndeterminados, IReadOnlySet<string> CamposRespondidos)
{
    /// <summary>
    /// A avaliação sem as modalidades que o Geo deixou sem decidir: a que falta responder e deriva de um derivado de residência
    /// indeterminado pode deixar de faltar com o Geo de volta, e por isso não gera recusa. A que não concorre a nenhuma
    /// modalidade está decidida, e a que falta responder por outro motivo também: essas seguem para as recusas.
    /// </summary>
    public ResultadoDaAvaliacaoDaInscricao SemAsModalidadesDoGeo(
        ResultadoDaAvaliacaoDaInscricao avaliacao, ConfiguracaoAvaliavel daPrimeiraOpcao, ConfiguracaoAvaliavel? daSegundaOpcao)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(daPrimeiraOpcao);

        return avaliacao with
        {
            Modalidades = SemSeDependeDoGeo(avaliacao.Modalidades, daPrimeiraOpcao, DerivadosIndeterminados),
            ModalidadesSegundaOpcao = avaliacao.ModalidadesSegundaOpcao is { } daSegunda && daSegundaOpcao is not null
                ? SemSeDependeDoGeo(daSegunda, daSegundaOpcao, DerivadosIndeterminados)
                : avaliacao.ModalidadesSegundaOpcao,
        };
    }

    private static ModalidadesDeConcorrencia SemSeDependeDoGeo(
        ModalidadesDeConcorrencia modalidades, ConfiguracaoAvaliavel configuracao, IReadOnlySet<string> derivadosIndeterminados) =>
        modalidades.Situacao == SituacaoDasModalidades.FaltaResponder
        && AvaliacaoDaInscricao.DerivadosDoSistemaDaModalidade(configuracao).Overlaps(derivadosIndeterminados)
            ? ModalidadesDeConcorrencia.SemDerivacao
            : modalidades;
}
