namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a unidade lê do cadastro das bancas de uma análise.</summary>
internal static class ProjecaoDoCadastroDasBancas
{
    internal static IReadOnlyList<BancaDaAnaliseDto> Bancas(
        AnaliseComBancas analise, IReadOnlyDictionary<Guid, SituacaoDaBancaAgora> situacoes, CadastrosDasAnalises cadastros) =>
        [.. analise.Bancas.Select((banca, posicao) => Banca(
            banca, posicao + 1, situacoes[banca.Id], analise.OrigemDa(banca), cadastros.PorBanca.GetValueOrDefault(banca.Id)))];

    /// <summary>Os parâmetros da entrevista que valem para a análise; nulo enquanto a unidade não os informou.</summary>
    internal static DefinicaoDosParametrosDaEntrevista? Parametros(AnaliseComBancas analise, CadastrosDasAnalises cadastros) =>
        cadastros.ParametrosDasEntrevistas.GetValueOrDefault(analise.PrimeiraBancaId);

    /// <summary>A revisão dos parâmetros da entrevista, a enviar no <c>If-Match</c> para mudá-los.</summary>
    internal static RevisaoDoRegistro RevisaoDosParametros(AnaliseComBancas analise, CadastrosDasAnalises cadastros) =>
        Parametros(analise, cadastros)?.ComoRevisao() ?? RevisaoDoRegistro.SemRegistro;

    /// <summary>Junta à análise os parâmetros opcionais da entrevista, que a unidade pode deixar sem definir.</summary>
    internal static AnaliseComBancasDto ComToleranciasEAntecedencia(
        AnaliseComBancasDto naLista, AnaliseComBancas analise, CadastrosDasAnalises cadastros)
    {
        DefinicaoDosParametrosDaEntrevista? parametros = Parametros(analise, cadastros);
        return naLista with
        {
            ToleranciaDeAtrasoDaPessoaCandidataEmMinutos = parametros?.ToleranciaDeAtrasoDaPessoaCandidataEmMinutos,
            ToleranciaDeAtrasoDaBancaEmMinutos = parametros?.ToleranciaDeAtrasoDaBancaEmMinutos,
            AntecedenciaMinimaDeAvisoEmHoras = parametros?.AntecedenciaMinimaDeAvisoEmHoras,
            DiscussaoGravada = parametros?.DiscussaoGravada,
        };
    }

    private static BancaDaAnaliseDto Banca(BancaDaAnalise banca, int numero, SituacaoDaBancaAgora agora, Guid? origem, CadastroNaRevisao? lido) =>
        new(banca.Id, numero, agora.Pronta, Integrantes(agora))
        {
            RegraDeDeliberacao = ProjecaoDaRegraDeDeliberacao.De(banca.RegraDeDeliberacao),
            ConsequenciaDaAusencia = Consequencia(banca.ConsequenciaDaAusencia),
            EncerraRecursoNaPrimeiraInstancia = banca.Tipo.EncerraRecursoNaPrimeiraInstancia,
            ImpedeQuemAvaliouDeJulgarORecurso = banca.ImpedeQuemAvaliouDeJulgarORecurso,
            Nome = lido?.Cadastro.Nome,
            Local = lido?.Cadastro.Local,
            LocalDoEdital = banca.Sessao?.Local,
            PeriodosDeTrabalho = PeriodosDeTrabalho(lido),
            Situacao = Situacao(lido),
            BancaDeOrigemId = origem,
            Etag = (lido?.Revisao ?? RevisaoDoRegistro.SemRegistro).ETag,
        };

    private static CodigoComRotulo<ConsequenciaDoDescumprimento>? Consequencia(ConsequenciaDoDescumprimento? declarada) =>
        declarada is { } consequencia ? CodigoComRotulo<ConsequenciaDoDescumprimento>.De(consequencia) : null;

    /// <summary>Os períodos de trabalho do cadastro; lista vazia quando a banca não tem cadastro.</summary>
    internal static IReadOnlyList<PeriodoDeTrabalhoDaBancaDto> PeriodosDeTrabalho(CadastroNaRevisao? lido) =>
        [.. (lido?.Cadastro.PeriodosDeTrabalho ?? [])
            .Select(static periodo => new PeriodoDeTrabalhoDaBancaDto(periodo.NumeroDaChamada, periodo.IniciaEm, periodo.TerminaEm))];

    private static CodigoComRotulo<SituacaoDoFuncionamentoDaBanca> Situacao(CadastroNaRevisao? lido) =>
        CodigoComRotulo<SituacaoDoFuncionamentoDaBanca>.De(lido?.Cadastro.EstaEncerrada() == true
            ? SituacaoDoFuncionamentoDaBanca.Encerrada
            : SituacaoDoFuncionamentoDaBanca.EmFuncionamento);

    private static IReadOnlyList<IntegranteDaBancaDto> Integrantes(SituacaoDaBancaAgora agora) =>
        [.. agora.Integrantes.Select(static integrante => new IntegranteDaBancaDto(
            integrante.Nome, CodigoComRotulo<FuncaoNaBanca>.De(integrante.Funcao)))];
}
