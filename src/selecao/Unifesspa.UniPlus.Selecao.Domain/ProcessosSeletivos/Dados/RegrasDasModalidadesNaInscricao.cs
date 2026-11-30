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
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A regra de aplicabilidade de cada modalidade ofertada, como vale na oferta, depende só de dados que o
/// formulário de inscrição coleta, diretamente ou pelos derivados que ela cita: a modalidade é decidida
/// na inscrição, e o dado que ela não pergunta deixaria a modalidade sem candidato que se saiba se
/// concorre a ela. Cada dado que falta é uma causa, na ocorrência da modalidade em cada oferta. No
/// processo de resultado importado, a modalidade vem com o candidato, e as regras não são avaliadas.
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

        if (configuracao.Identidade.OrigemCandidatos != OrigemCandidatos.InscricaoPropria)
        {
            return [];
        }

        DadosDaInscricao inscricao = DadosDaInscricao.De(configuracao, dados.MembroPorAgregado);
        return [.. Ocorrencias(configuracao).SelectMany(ocorrencia => RecusasDaOcorrencia(inscricao, dados, ocorrencia))];
    }

    // A oferta se percorre na ordem em que o documento a trouxe; dentro dela, as modalidades seguem a posição que cada uma tem.
    private static IEnumerable<Ocorrencia> Ocorrencias(ConfiguracaoDeclarada configuracao)
    {
        List<ModalidadeSelecionada> ofertadas = [.. configuracao.Vagas.DistribuicaoVagas.SelectMany(static d => d.Modalidades)];
        return configuracao.Vagas.DistribuicaoVagas
            .SelectMany((distribuicao, oferta) => distribuicao.Modalidades.Select((modalidade, posicao) => (Oferta: oferta, Posicao: posicao, Modalidade: modalidade)))
            .OrderBy(par => configuracao.Origem.PosicaoDeOrigem(LeituraDasDistribuicoesDeVagas.Lista, par.Oferta))
            .ThenBy(static par => par.Posicao)
            .Select(par => (par.Oferta, par.Posicao, par.Modalidade, Regra: DerivacoesDaOferta.RegraNaOferta(ofertadas, par.Modalidade)))
            .Where(static par => par.Regra is not null)
            .Select(static par => new Ocorrencia(par.Oferta, par.Posicao, par.Modalidade, par.Regra!));
    }

    private static IEnumerable<FieldError> RecusasDaOcorrencia(DadosDaInscricao inscricao, DadosDeModalidade dados, Ocorrencia ocorrencia) =>
        DadosForaDaInscricao(inscricao, ocorrencia.Regra)
            .Select(dado => new FieldError(
                ocorrencia.Campo,
                new DomainError(ProcessoSeletivoErrorCodes.RegraDeModalidadeCitaDadoNaoColetado, Mensagem(ocorrencia.Modalidade, dados.NomeDoDado(dado))),
                Origem: dado));

    private static string Mensagem(ModalidadeSelecionada modalidade, string? nomeDoDado) =>
        nomeDoDado is null
            ? $"A regra da modalidade {modalidade.CodigoENome} depende de um dado que o formulário de inscrição não pergunta."
            : $"A regra da modalidade {modalidade.CodigoENome} depende do dado '{nomeDoDado}', que o formulário de inscrição não pergunta.";

    /// <summary>Todos os dados citados pela regra que o formulário de inscrição não coleta, sem repetição, na ordem da citação.</summary>
    private static IEnumerable<string> DadosForaDaInscricao(DadosDaInscricao inscricao, PredicadoDnf regra) =>
        regra.DadosCitados
            .SelectMany(citado => DadosForaDaInscricao(inscricao, citado, new HashSet<string>(StringComparer.Ordinal)))
            .Distinct(StringComparer.Ordinal);

    /// <summary>
    /// Os dados de que o dado depende e que o formulário de inscrição não coleta: o próprio, quando nem a
    /// inscrição o pergunta nem o processo o deriva; as dependências do derivado; ou, no agregado sobre
    /// grupo repetível, o campo de membro que nenhum grupo da inscrição pergunta.
    /// </summary>
    private static IEnumerable<string> DadosForaDaInscricao(DadosDaInscricao inscricao, string dado, HashSet<string> emAvaliacao)
    {
        if (inscricao.Coletados.Contains(dado) || !emAvaliacao.Add(dado))
        {
            return [];
        }

        // O agregado se calcula sobre as ocorrências do grupo: basta que um grupo da inscrição
        // pergunte o campo de membro. Citado sozinho, o campo de grupo não decide a modalidade.
        return inscricao.MembroPorAgregado.TryGetValue(dado, out string? membro)
            ? (inscricao.CamposDosGrupos.Contains(membro) ? [] : [membro])
            : DependenciasForaDaInscricao(inscricao, dado, emAvaliacao);
    }

    private static IEnumerable<string> DependenciasForaDaInscricao(DadosDaInscricao inscricao, string dado, HashSet<string> emAvaliacao) =>
        inscricao.EhDerivado(dado)
            ? FaseEfetivaDoDado.DependenciasDoDado(inscricao.Configuracao, dado, inscricao.MembroPorAgregado)
                .SelectMany(dependencia => DadosForaDaInscricao(inscricao, dependencia, emAvaliacao))
            : [dado];

    private sealed record Ocorrencia(int Oferta, int Posicao, ModalidadeSelecionada Modalidade, PredicadoDnf Regra)
    {
        /// <summary>O campo da ocorrência da modalidade na oferta, pela posição canônica de cada item.</summary>
        internal string Campo => $"{LeituraDasDistribuicoesDeVagas.Lista}[{Oferta}].modalidadeIds[{Posicao}]";
    }

    private sealed record DadosDaInscricao(
        ConfiguracaoDeclarada Configuracao,
        IReadOnlySet<string> Coletados,
        IReadOnlySet<string> CamposDosGrupos,
        IReadOnlyDictionary<string, string> MembroPorAgregado)
    {
        internal static DadosDaInscricao De(ConfiguracaoDeclarada configuracao, IReadOnlyDictionary<string, string> membroPorAgregado) =>
            new(configuracao, configuracao.DadosDaInscricao(), CamposDosGruposDaInscricao(configuracao), membroPorAgregado);

        internal bool EhDerivado(string dado) =>
            Configuracao.DerivacoesEfetivas().Any(d => string.Equals(d.CodigoDado, dado, StringComparison.Ordinal))
            || DerivadosDoSistema.Dependencias.ContainsKey(dado);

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
