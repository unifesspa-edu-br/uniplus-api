namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// As 21 operações de escrita da configuração que só o rascunho aceita, cada uma
/// com a chamada que reaplica o valor que o processo já tem (sucesso garantido sobre um processo
/// conforme) e, nas que verificam argumento antes da guarda, a chamada com o argumento nulo.
/// </summary>
internal sealed record OperacaoDeEdicao(
    string Nome,
    Func<ProcessoSeletivo, Result> Reaplicar,
    Func<ProcessoSeletivo, Result>? ComArgumentoInvalido = null)
{
    private const PapelDoFormularioDeTeste Inscricao = PapelDoFormularioDeTeste.Inscricao;

    internal static readonly IReadOnlyList<OperacaoDeEdicao> Todas =
    [
        new(nameof(ProcessoSeletivo.DefinirOpcoesDoDado),
            p => p.DefinirOpcoesSemLimites("DADO_DE_TESTE", [OpcaoDoDado.Criar("DADO_DE_TESTE", "A", "A", 0).Value!]),
            p => p.DefinirOpcoesSemLimites("DADO_DE_TESTE", null!)),
        new(nameof(ProcessoSeletivo.DefinirEtapas),
            p => p.DefinirEtapas([.. p.Etapas], new([])),
            p => p.DefinirEtapas(null!, new([]))),
        new(nameof(ProcessoSeletivo.DefinirAtendimentoEspecializado),
            p => p.DefinirAtendimentoEspecializado(p.AtendimentoEspecializado!),
            p => p.DefinirAtendimentoEspecializado(null!)),
        new(nameof(ProcessoSeletivo.DefinirDistribuicaoVagas),
            p => p.DefinirDistribuicaoVagas([.. p.DistribuicaoVagas], DadosDeModalidadeDeTeste.DoCatalogo),
            p => p.DefinirDistribuicaoVagas(null!, DadosDeModalidadeDeTeste.DoCatalogo)),
        new(nameof(ProcessoSeletivo.DefinirOpcoesDeCurso),
            p => p.DefinirOpcoesDeCurso(new(p.OpcoesDeCurso.Numero!.Value, false))),
        new(nameof(ProcessoSeletivo.DefinirFada),
            p => p.DefinirFada(p.AplicaFada!.Value, p.Fada)),
        new(nameof(ProcessoSeletivo.DefinirConfiguracaoDivulgacao),
            p => p.DefinirConfiguracaoDivulgacao(p.ConfiguracaoDivulgacao)),
        new(nameof(ProcessoSeletivo.DefinirTaxaInscricao),
            p => p.DefinirTaxaInscricao(p.ConfiguracaoTaxaInscricao)),
        new(nameof(ProcessoSeletivo.DefinirCascataRemanejamento),
            p => p.DefinirCascataRemanejamento(p.Cascata)),
        new(nameof(ProcessoSeletivo.DefinirCriteriosDesempate),
            p => p.DefinirCriteriosDesempate([.. p.CriteriosDesempate]),
            p => p.DefinirCriteriosDesempate(null!)),
        new(nameof(ProcessoSeletivo.DefinirClassificacao),
            p => p.DefinirClassificacao(p.Classificacao!),
            p => p.DefinirClassificacao(null!)),
        new(nameof(ProcessoSeletivo.DefinirFormulario),
            p =>
            {
                FormularioProcesso formulario = p.FormularioDe(Inscricao)!;
                return p.DefinirFormulario(Inscricao, formulario.FaseId, formulario.Titulo, [.. formulario.Paginas]);
            },
            p => p.DefinirFormulario(Inscricao, null, null, null!)),
        new(nameof(ProcessoSeletivo.DefinirTermosDoFormulario),
            p => p.DefinirTermosDoFormulario(Inscricao, []),
            p => p.DefinirTermosDoFormulario(Inscricao, null!)),
        new(nameof(ProcessoSeletivo.DefinirCronogramaFases),
            p => p.DefinirCronogramaFases([.. p.CronogramaFases], [], new([])),
            p => p.DefinirCronogramaFases(null!, [], new([]))),
        new(nameof(ProcessoSeletivo.DefinirDocumentosExigidos),
            p => p.DefinirDocumentosExigidos([.. p.RegrasDeComprovacaoSemGrupo]),
            p => p.DefinirDocumentosExigidos(null!)),
        new(nameof(ProcessoSeletivo.DefinirDadosColetados),
            p => p.DefinirDadosColetados(Inscricao, [.. p.DadosColetados.Where(f => f.FormularioId == p.FormularioDe(Inscricao)!.Id)]),
            p => p.DefinirDadosColetados(Inscricao, null!)),
        new(nameof(ProcessoSeletivo.DefinirRegrasDerivacao),
            p => p.DefinirRegrasDerivacao([.. p.RegrasDerivacao]),
            p => p.DefinirRegrasDerivacao(null!)),
        new(nameof(ProcessoSeletivo.DefinirReferenciaTemporalDados),
            p => p.DefinirReferenciaTemporalDados(p.ReferenciaTemporalDados)),
        new(nameof(ProcessoSeletivo.DefinirIdentificadorLegivel),
            p => p.DefinirIdentificadorLegivel(p.Identidade.IdentificadorLegivel!.Value),
            p => p.DefinirIdentificadorLegivel(default)),
        new(nameof(ProcessoSeletivo.DefinirLocalidade),
            p => p.DefinirLocalidade(p.Localidade!)),
        new(nameof(ProcessoSeletivo.DefinirAlgoritmoContagemPrazo),
            p => p.DefinirAlgoritmoContagemPrazo(
                ProcessoConformeFactory.Regra(ConvencaoDeContagemDoPrazo.AvancaDataUtil.Codigo(), "d"))),
    ];

    internal static OperacaoDeEdicao Por(string nome) => Todas.Single(o => o.Nome == nome);
}
