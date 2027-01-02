namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A regra de aplicabilidade de cada modalidade ofertada, como vale na oferta, depende só de dados que o
/// formulário de inscrição coleta, diretamente ou pelos derivados que ela cita: a modalidade é decidida
/// na inscrição, e o dado que ela não pergunta deixaria a modalidade sem candidato que se saiba se
/// concorre a ela. Cada dado que falta é uma causa, na ocorrência da modalidade em cada oferta. No
/// processo de resultado importado, a modalidade vem com o candidato, e as regras não são avaliadas. O dado
/// que só está em parte do documento não adotada, e que pode ser da inscrição, não é causa: a causa é a da
/// parte ou a da fase dela, e o item do painel fica pendente.
/// </summary>
/// <remarks>
/// É também a conferência das citações das derivações da oferta: a modalidade do candidato cita o
/// que as regras citam, e a opção pelas cotas só é derivada quando uma regra a cita. A mensagem nomeia a
/// modalidade por código e nome e o dado pelo nome do catálogo; o código do dado fica na origem da causa.
/// </remarks>
internal static class RegrasDasModalidadesNaInscricao
{
    internal static IReadOnlyList<FieldError> Recusas(ConfiguracaoDeclarada configuracao, DadosDeModalidade dados)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(dados);

        return
        [
            .. ForaDaInscricao(configuracao, dados)
                .Where(static citado => !citado.Dado.NaoLido)
                .Select(citado => Recusa(citado.Modalidade, citado.Dado.Codigo, dados)),
        ];
    }

    /// <summary>Se a regra de alguma modalidade ofertada depende de dado que só está em parte do documento que a leitura não adotou.</summary>
    internal static bool AlgumaCitaDadoNaoLido(ConfiguracaoDeclarada configuracao, DadosDeModalidade dados)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(dados);

        return ForaDaInscricao(configuracao, dados).Any(static citado => citado.Dado.NaoLido);
    }

    private static IEnumerable<(ModalidadeNaOferta Modalidade, DadoForaDaInscricao Dado)> ForaDaInscricao(ConfiguracaoDeclarada configuracao, DadosDeModalidade dados)
    {
        if (configuracao.Identidade.OrigemCandidatos != OrigemCandidatos.InscricaoPropria)
        {
            return [];
        }

        DadosDaInscricao inscricao = DadosDaInscricao.De(configuracao, dados.MembroPorAgregado);
        return Ocorrencias(configuracao)
            .SelectMany(ocorrencia => DadosForaDaInscricao(inscricao, ocorrencia.Regra).Select(dado => (ocorrencia.Modalidade, dado)));
    }

    // A oferta se percorre na ordem em que o documento a trouxe; dentro dela, as modalidades seguem a posição que cada uma tem.
    private static IEnumerable<(ModalidadeNaOferta Modalidade, PredicadoDnf Regra)> Ocorrencias(ConfiguracaoDeclarada configuracao)
    {
        List<ModalidadeSelecionada> ofertadas = [.. configuracao.Vagas.DistribuicaoVagas.SelectMany(static d => d.Modalidades)];
        return ModalidadeNaOferta.Ocorrencias(configuracao.Vagas.DistribuicaoVagas, configuracao.Origem)
            .Select(ocorrencia => (Modalidade: ocorrencia, Regra: DerivacoesDaOferta.RegraNaOferta(ofertadas, ocorrencia.Modalidade)))
            .Where(static par => par.Regra is not null)
            .Select(static par => (par.Modalidade, par.Regra!));
    }

    private static FieldError Recusa(ModalidadeNaOferta ocorrencia, string dado, DadosDeModalidade dados) =>
        new(ocorrencia.Campo,
            new DomainError(ProcessoSeletivoErrorCodes.RegraDeModalidadeCitaDadoNaoColetado, Mensagem(ocorrencia.Modalidade, dados.NomeDoDado(dado))),
            Origem: dado);

    private static string Mensagem(ModalidadeSelecionada modalidade, string? nomeDoDado) =>
        nomeDoDado is null
            ? $"A regra da modalidade {modalidade.CodigoENome} depende de um dado que o formulário de inscrição não pergunta."
            : $"A regra da modalidade {modalidade.CodigoENome} depende do dado '{nomeDoDado}', que o formulário de inscrição não pergunta.";

    /// <summary>Todos os dados citados pela regra que o formulário de inscrição não coleta, sem repetição, na ordem da citação.</summary>
    private static IEnumerable<DadoForaDaInscricao> DadosForaDaInscricao(DadosDaInscricao inscricao, PredicadoDnf regra) =>
        regra.DadosCitados
            .SelectMany(citado => DadosForaDaInscricao(inscricao, citado, new HashSet<string>(StringComparer.Ordinal)))
            .Distinct();

    /// <summary>
    /// Os dados de que o dado depende e que o formulário de inscrição não coleta: o próprio, quando nem a
    /// inscrição o pergunta nem o processo o deriva; as dependências do derivado; ou, no agregado sobre
    /// grupo repetível, o campo de membro que nenhum grupo da inscrição pergunta. O dado enviado em parte não
    /// adotada é conferido antes das dependências: o cálculo recusado não acusa os dados de que dependeria.
    /// </summary>
    private static IEnumerable<DadoForaDaInscricao> DadosForaDaInscricao(DadosDaInscricao inscricao, string dado, HashSet<string> emAvaliacao)
    {
        if (inscricao.Coletados.Contains(dado) || !emAvaliacao.Add(dado))
        {
            return [];
        }

        // O agregado se calcula sobre as ocorrências do grupo: basta que um grupo da inscrição
        // pergunte o campo de membro. Citado sozinho, o campo de grupo não decide a modalidade.
        return inscricao.MembroPorAgregado.TryGetValue(dado, out string? membro)
            ? (inscricao.CamposDosGrupos.Contains(membro) ? [] : [new(membro, inscricao.MembroNaoLido(membro))])
            : inscricao.DadoNaoLido(dado) ? [new(dado, NaoLido: true)] : DependenciasForaDaInscricao(inscricao, dado, emAvaliacao);
    }

    private static IEnumerable<DadoForaDaInscricao> DependenciasForaDaInscricao(DadosDaInscricao inscricao, string dado, HashSet<string> emAvaliacao) =>
        inscricao.EhDerivado(dado)
            ? FaseEfetivaDoDado.DependenciasDoDado(inscricao.Configuracao, dado, inscricao.MembroPorAgregado)
                .SelectMany(dependencia => DadosForaDaInscricao(inscricao, dependencia, emAvaliacao))
            : [new(dado, NaoLido: false)];

    /// <summary>O dado que a inscrição não coleta, e se ele só está em parte do documento que a leitura não adotou e que pode ser da inscrição.</summary>
    private readonly record struct DadoForaDaInscricao(string Codigo, bool NaoLido);

    private sealed record DadosDaInscricao(
        ConfiguracaoDeclarada Configuracao,
        IReadOnlySet<string> Coletados,
        IReadOnlySet<string> CamposDosGrupos,
        IReadOnlyDictionary<string, string> MembroPorAgregado)
    {
        internal static DadosDaInscricao De(ConfiguracaoDeclarada configuracao, IReadOnlyDictionary<string, string> membroPorAgregado) =>
            new(configuracao, configuracao.DadosDaInscricao(), CamposDosGruposDaInscricao(configuracao), membroPorAgregado);

        internal bool EhDerivado(string dado) => TemCalculoAdotado(dado) || DerivadosDoSistema.Dependencias.ContainsKey(dado);

        internal bool DadoNaoLido(string dado) => !TemCalculoAdotado(dado) && Configuracao.Origem.ItemOuCalculoDaInscricaoEnviadoSemAdocao(dado);

        internal bool MembroNaoLido(string membro) => Configuracao.Origem.GrupoDoDadoDaInscricaoEnviadoSemAdocao(membro) is not null;

        private bool TemCalculoAdotado(string dado) =>
            Configuracao.DerivacoesEfetivas().Any(d => string.Equals(d.CodigoDado, dado, StringComparison.Ordinal));

        private static HashSet<string> CamposDosGruposDaInscricao(ConfiguracaoDeclarada configuracao)
        {
            HashSet<CodigoDoFormulario> codigosDaInscricao =
                [.. FormulariosDaInscricao.De(configuracao.Coleta.FormulariosDeclarados, configuracao.Cronograma.CronogramaFases).Select(static formulario => formulario.Codigo)];
            HashSet<Guid> formulariosDaInscricao =
                [.. configuracao.Coleta.Formularios.Where(formulario => codigosDaInscricao.Contains(formulario.Codigo)).Select(static formulario => formulario.Id)];

            return new(
                configuracao.Coleta.GruposColetados
                    .Where(grupo => grupo.FormularioId is { } formularioId && formulariosDaInscricao.Contains(formularioId))
                    .SelectMany(static grupo => grupo.Subitens)
                    .Select(static campo => campo.DadoCodigo),
                StringComparer.Ordinal);
        }
    }
}
