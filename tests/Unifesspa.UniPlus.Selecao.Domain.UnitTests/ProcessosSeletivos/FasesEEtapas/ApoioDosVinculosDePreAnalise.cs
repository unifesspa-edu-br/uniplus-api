namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O processo com etapas e formulários que declaram chaves da pré-análise, e a conferência dessas chaves.</summary>
internal static class ApoioDosVinculosDePreAnalise
{
    internal const string ChaveDaFase = "fase";
    internal const string Vinculo = "ProcessoSeletivo.VinculoDePreAnaliseIncoerente";

    /// <summary>A etapa que o processo precisa para compor a nota, depois das que o teste declara, sem alterar a posição delas.</summary>
    private static EtapaProcesso EtapaQueComponeANota => Etapa("base_da_nota", CaraterEtapa.Classificatoria, 99);

    internal static EtapaProcesso Etapa(string chave, CaraterEtapa carater, int ordem, VinculosDaPreAnalise? vinculos = null, string? faseCodigo = "RESULTADO_FINAL")
    {
        bool conferencia = carater == CaraterEtapa.Conferencia;
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.CriarComCaracteristicas(
            Guid.CreateVersion7(), "TIPO", "Tipo", new(!conferencia, false, false, false, conferencia)).Value!;
        DeclaracaoDaAvaliacaoDaEtapa avaliacao = conferencia
            ? new(null, null, null, null, null, null, null)
            : new(1m, null, 10m, null, FormaDeAvaliacao.Objetiva, null, null);

        return EtapaProcesso.Criar(
            ChaveLocal.Criar(chave).Value,
            new IdentificacaoDaEtapa($"Etapa {chave}", carater, tipo, ordem, faseCodigo, vinculos),
            avaliacao).Value!;
    }

    /// <summary>A etapa como a hidratação a devolve, sem conferir a declaração: guarda até a combinação que a gravação recusa.</summary>
    internal static EtapaProcesso Hidratada(string chave, CaraterEtapa carater, int ordem, VinculosDaPreAnalise vinculos)
    {
        EtapaProcesso conferida = Etapa(chave, carater, ordem);
        IdentificacaoDaEtapa identificacao = new($"Etapa {chave}", carater, conferida.TipoEtapa, ordem, "RESULTADO_FINAL", vinculos);

        return EtapaProcesso.Reidratar(ChaveLocal.Criar(chave).Value, Guid.CreateVersion7(), identificacao, new(null, null, null, null, null, null, null), null);
    }

    internal static EtapaProcesso Conferencia(string chave, int ordem, VinculosDaPreAnalise? vinculos = null) =>
        Etapa(chave, CaraterEtapa.Conferencia, ordem, vinculos);

    internal static EtapaProcesso Analise(string chave, int ordem, string? preAnalise) =>
        Etapa(chave, CaraterEtapa.Classificatoria, ordem, new(null, null, preAnalise));

    internal static ProcessoSeletivo Processo(IReadOnlyList<string?> produtorasDosFormularios, params EtapaProcesso[] etapas)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        processo.DefinirEtapas([.. etapas, EtapaQueComponeANota], new([])).IsSuccess.Should().BeTrue();
        for (int posicao = 0; posicao < produtorasDosFormularios.Count; posicao++)
        {
            DefinirFormulario(processo, $"FORM_{posicao}", produtorasDosFormularios[posicao]);
        }

        return processo;
    }

    internal static ProcessoSeletivo Processo(params EtapaProcesso[] etapas) => Processo([], etapas);

    internal static void DefinirFormulario(ProcessoSeletivo processo, string codigo, string? etapaProdutora) =>
        processo.DefinirFormulario(
            new FormularioDeclarado(CodigoDoFormulario.Criar(codigo).Value!, processo.CronogramaFases.Single().Id, false),
            null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao), itensDaCriacao: null,
            new(null, null, etapaProdutora), CatalogoDosDadosCitados.Vazio).IsSuccess.Should().BeTrue();

    internal static IReadOnlyList<FieldError> Conferir(ProcessoSeletivo processo) =>
        ConferenciaDosVinculosDePreAnalise.Conferir(processo.Declaracao());

    internal static string[] Campos(IReadOnlyList<FieldError> recusas) => [.. recusas.Select(static recusa => recusa.Field!)];
}
