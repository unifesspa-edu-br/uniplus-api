namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

internal sealed record DadosDaLinhaDoRecurso
{
    internal required Guid ProcessoId { get; init; }
    internal required RecursoQueAguardaBanca Recurso { get; init; }
    internal required LugarAlcancado Lugar { get; init; }
    internal required OpcoesDoRecursoSemBanca Opcoes { get; init; }
    internal BancasDoRecurso? BancasDaChamada { get; init; }
    internal required IReadOnlyList<BancaDeclarada> BancasForaDeChamada { get; init; }
    internal Guid? BancaDoParecerId { get; init; }
    internal required string NumeroInscricao { get; init; }
    internal string? Nome { get; init; }
    internal int? NumeroChamada { get; init; }
    internal required IReadOnlyDictionary<Guid, CadastroNaRevisao> Cadastros { get; init; }
    internal required IReadOnlyDictionary<Guid, int> NumerosDasBancas { get; init; }

    public override string ToString() => nameof(DadosDaLinhaDoRecurso);
}

internal static class LinhaDoRecursoSemBanca
{
    internal static RecursoSemBancaDto Montar(DadosDaLinhaDoRecurso dados) => new()
    {
        ProcessoId = dados.ProcessoId,
        JulgamentoId = dados.Recurso.JulgamentoId,
        NumeroInscricao = dados.NumeroInscricao,
        Nome = dados.Nome,
        Modalidade = Modalidade(dados),
        Chamada = Chamada(dados),
        RecebidoEm = dados.Recurso.ApresentadoEm,
        Contestado = Contestado(dados),
        QuemEscolheABanca = QuemEscolhe(dados.Opcoes),
        Acoes = Acoes(dados.Opcoes),
        BancaDoParecer = Parecer(dados),
        Bancas = Bancas(dados),
    };

    private static ContestacaoDoRecursoDto Contestado(DadosDaLinhaDoRecurso dados) => new(
        dados.Recurso.EtapaProcessoId is null ? new(dados.Lugar.FaseId, dados.Lugar.FaseNome) : null,
        dados.Recurso.EtapaProcessoId is Guid id ? new(id, dados.Lugar.EtapaNome!) : null,
        CodigoComRotulo<TipoMotivoDeDecisao>.De(dados.Recurso.TipoDeDecisao));

    private static ModalidadeNaAnaliseDto? Modalidade(DadosDaLinhaDoRecurso dados) =>
        dados.Recurso.ChamadaId is not null && dados.BancasDaChamada?.GrupoDeVagasDaConvocacao is GrupoDeVagasDeOrigemView grupo
            ? new(grupo.ModalidadeCodigo, grupo.ModalidadeNome) : null;

    private static ChamadaDaConvocacaoDto? Chamada(DadosDaLinhaDoRecurso dados) =>
        dados.Recurso.ChamadaId is Guid id && dados.NumeroChamada is int numero ? new(id, numero) : null;

    private static CodigoComRotulo<QuemEscolheABancaDoRecurso>? QuemEscolhe(OpcoesDoRecursoSemBanca opcoes) =>
        opcoes.QuemEscolheABanca is { } quem ? CodigoComRotulo<QuemEscolheABancaDoRecurso>.De(quem) : null;

    private static string[] Acoes(OpcoesDoRecursoSemBanca opcoes)
    {
        List<string> acoes = [];
        if (opcoes.QuemEscolheABanca is null) return [];
        if (opcoes.PodeEncaminhar) acoes.Add("ENCAMINHAR");
        if (opcoes.PodeIndicar) acoes.Add("INDICAR_BANCA");
        return [.. acoes];
    }

    private static BancaDoRecursoDto? Parecer(DadosDaLinhaDoRecurso dados)
    {
        if (dados.Recurso.ChamadaId is null || dados.BancasDaChamada is not { Dedicadas: false } bancas) return null;
        BancaDeclarada? banca = bancas.QueAtendem.FirstOrDefault(item => item.Id == dados.BancaDoParecerId);
        return banca is null ? null : new(banca.Id, dados.NumerosDasBancas[banca.Id],
            dados.Cadastros.GetValueOrDefault(banca.Id)?.Cadastro.Nome);
    }

    private static BancaParaORecursoDto[] Bancas(DadosDaLinhaDoRecurso dados)
    {
        IReadOnlyList<BancaDeclarada> bancas = dados.Recurso.ChamadaId is null
            ? dados.BancasForaDeChamada : dados.BancasDaChamada?.QueAtendem ?? [];
        return [.. bancas.Select(banca => Banca(banca, dados))];
    }

    private static BancaParaORecursoDto Banca(BancaDeclarada banca, DadosDaLinhaDoRecurso dados)
    {
        bool podeReceber = dados.Opcoes.BancasQuePodemReceber.Contains(banca.Id);
        CadastroNaRevisao? cadastro = dados.Cadastros.GetValueOrDefault(banca.Id);
        return new(banca.Id, dados.NumerosDasBancas[banca.Id], cadastro?.Cadastro.Nome,
            podeReceber, podeReceber ? ProjecaoDoCadastroDasBancas.PeriodosDeTrabalho(cadastro) : null);
    }
}
