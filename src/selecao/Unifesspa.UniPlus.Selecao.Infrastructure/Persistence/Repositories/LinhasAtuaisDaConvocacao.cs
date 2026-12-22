namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Das linhas que as convocações da inscrição já guardaram, as que a gravação de um formulário pode alterar ou apagar. O que o
/// formulário não pergunta na versão da chamada fica de fora, para não ser apagado; entra o que outro formulário tenha
/// guardado com a mesma chave de uma linha desejada, porque a chave é única na inscrição.
/// </summary>
internal sealed class LinhasAtuaisDaConvocacao
{
    private readonly LinhasDaInscricao _guardadas;
    private readonly LinhasDaInscricao _desejadas;
    private readonly PreenchimentoDaConvocacao _preenchimento;
    private readonly Guid _preenchimentoId;
    private readonly HashSet<Guid> _doFormulario;

    /// <param name="guardadas">Tudo o que as convocações da inscrição guardaram, de qualquer formulário.</param>
    /// <param name="desejadas">O que o formulário passa a ter.</param>
    /// <param name="preenchimento">O que se grava.</param>
    public LinhasAtuaisDaConvocacao(LinhasDaInscricao guardadas, LinhasDaInscricao desejadas, PreenchimentoDaConvocacao preenchimento)
    {
        _guardadas = guardadas;
        _desejadas = desejadas;
        _preenchimento = preenchimento;
        _preenchimentoId = desejadas.Preenchimentos.Single().Id;
        _doFormulario = [.. guardadas.Preenchimentos.Where(p => p.FormularioCodigo == preenchimento.FormularioCodigo).Select(static p => p.Id)];
    }

    private FormulariosDasRespostas Coletados => _preenchimento.Conteudo.FormulariosDasRespostas;

    public LinhasDaInscricao Selecionar()
    {
        List<OcorrenciaDeGrupoDaInscricaoRecord> pessoas = Pessoas();
        HashSet<Guid> idsDasPessoas = [.. pessoas.Select(static p => p.Id)];
        HashSet<string> desejados = DadosDesejados();

        return new(
            [.. _guardadas.Respostas.Where(r => r.OcorrenciaId is { } id
                ? idsDasPessoas.Contains(id) && Coletado(r.DadoCodigo) : PodeAlterar(r.DadoCodigo, r.PreenchimentoId, desejados))],
            [.. _guardadas.Enderecos.Where(e => e.OcorrenciaId is { } id
                ? idsDasPessoas.Contains(id) && Coletado(e.DadoCodigo) : PodeAlterar(e.DadoCodigo, e.PreenchimentoId, desejados))],
            pessoas,
            [.. _guardadas.Aceites.Where(a => a.PreenchimentoId == _preenchimentoId)],
            _guardadas.Preenchimentos);
    }

    private HashSet<string> DadosDesejados() =>
        [.. _desejadas.Respostas.Where(static r => r.OcorrenciaId is null).Select(static r => r.DadoCodigo),
            .. _desejadas.Enderecos.Where(static e => e.OcorrenciaId is null).Select(static e => e.DadoCodigo)];

    private bool Coletado(string dado) => _preenchimento.Conteudo.DefinicoesDasRespostas.ContainsKey(dado);

    private bool PodeAlterar(string dado, Guid preenchimento, HashSet<string> desejados) =>
        DoFormulario(Coletados.FormularioDoDado(dado)) && (_doFormulario.Contains(preenchimento) || desejados.Contains(dado));

    private List<OcorrenciaDeGrupoDaInscricaoRecord> Pessoas()
    {
        HashSet<(string, string)> desejadas = [.. _desejadas.Ocorrencias.Select(static p => (p.GrupoCodigo, p.MembroId))];
        return [.. _guardadas.Ocorrencias.Where(p => DoFormulario(Coletados.FormularioDoGrupo(p.GrupoCodigo))
            && (_doFormulario.Contains(p.PreenchimentoId) || desejadas.Contains((p.GrupoCodigo, p.MembroId))))];
    }

    private bool DoFormulario(string? codigo) => codigo == _preenchimento.FormularioCodigo;
}
