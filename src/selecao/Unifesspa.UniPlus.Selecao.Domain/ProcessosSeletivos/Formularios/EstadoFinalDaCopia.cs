namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O estado do processo depois da cópia substituir o conteúdo do formulário existente, conferido antes de qualquer mutação.</summary>
internal sealed record EstadoFinalDaCopia(
    ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, FormularioProcesso existente, HashSet<string> daCopia,
    IReadOnlySet<string> dadosRecusados)
{
    private DadoColetado[] Itens =>
        [.. configuracao.Coleta.Itens.Where(f => f.FormularioId != existente.Id && !daCopia.Contains(f.DadoCodigo)), .. copia.Conteudo.Itens];

    private IReadOnlyList<ConfiguracaoDerivacaoDado> Derivacoes => DerivacoesDaOferta.Efetivas(
        [.. configuracao.Coleta.RegrasDerivacao, .. copia.DerivacoesNovas], configuracao.Vagas.DistribuicaoVagas);

    private Dictionary<string, IReadOnlyCollection<string>> Dependencias => ConhecimentoDosDados.MapaDeDerivacoes(Derivacoes, copia.CatalogoDosDados.DependenciasDosDerivados);

    private bool DaInscricao => configuracao.EhDaInscricao(existente.Declarado);

    // O formulário da inscrição cita só os campos dele; o outro cita também os da inscrição, como ficam depois da cópia.
    private HashSet<string> CitaveisDaInscricao => DaInscricao
        ? new(StringComparer.Ordinal)
        : PartesDoFormulario.DadosDosFormularios(Itens, configuracao.IdsDaInscricao());

    public IReadOnlyList<FieldError> Conferir(FormularioProcesso novo)
    {
        IReadOnlyList<FieldError> erros = RecusasDasCitacoes(novo);
        if (erros.Count > 0) return erros;
        return CitacoesOrfas(novo, CitacoesDosFormularios.DependenciasDe(copia.Conteudo.Itens, Citaveis(novo), Dependencias, copia.Conteudo.Grupos));
    }

    public IReadOnlyList<FieldError> RecusasDasCitacoes(FormularioProcesso novo)
    {
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(configuracao, copia.CatalogoDosDados)
            .ComACopia(ColetaDoFormulario.DaCopia(novo, copia), copia.DerivacoesNovas);
        HashSet<string> citaveis = Citaveis(novo);
        List<FieldError> erros = [.. ConferenciaDaFaseDosDadosCalculados.Conferir(conhecimento, copia, novo)
            .Where(e => e.Origem is null || !dadosRecusados.Contains(e.Origem))];
        erros.AddRange(RecusasDaOrdem(novo, citaveis));
        return erros;
    }

    private HashSet<string> Citaveis(FormularioProcesso novo)
    {
        HashSet<string> citaveis = CitaveisDaInscricao;
        citaveis.UnionWith(ConhecimentoDosDados.Da(configuracao, copia.CatalogoDosDados)
            .ComACopia(ColetaDoFormulario.DaCopia(novo, copia), copia.DerivacoesNovas).CalculadosQueNaoDependemDeResposta());
        citaveis.UnionWith(dadosRecusados);
        return citaveis;
    }

    private List<FieldError> RecusasDaOrdem(FormularioProcesso novo, HashSet<string> citaveis)
    {
        if (CitacoesDosFormularios.ValidarGrafoDeDados(novo.Paginas, copia.Conteudo.Itens, copia.Conteudo.Grupos, citaveis, Dependencias) is { } grafo)
            return [new("itens", grafo)];
        List<FieldError> erros = FormaDoTermo.ConferirUnicidade([.. copia.Conteudo.Termos.Select(static t => ((string?, int)?)(t.Codigo, t.Ordem))]);
        DependenciasDoFormulario dependencias = CitacoesDosFormularios.DependenciasDe(copia.Conteudo.Itens, citaveis, Dependencias, copia.Conteudo.Grupos);
        erros.AddRange(CitacoesDosFormularios.RecusasDosTermos(copia.Conteudo.Termos, dependencias));
        return erros;
    }

    private FieldError[] CitacoesOrfas(FormularioProcesso novo, DependenciasDoFormulario dependencias)
    {
        IEnumerable<DomainError> dosOutros = DaInscricao
            ? CitacoesDosFormularios.CitacoesQueFicariamOrfas(
                configuracao, DaInscricaoDepois(), outro => [.. Itens.Where(f => f.FormularioId == outro.Id)], Dependencias, copia.CatalogoDosDados)
            : [];
        DomainError? doNovo = CitacoesDosFormularios.CitacaoInvalida(novo.Paginas, copia.Conteudo.Itens, copia.Conteudo.Termos, copia.Conteudo.Grupos, dependencias);
        return [.. dosOutros.Concat(doNovo is null ? [] : [doNovo]).Select(static recusa => new FieldError(null, recusa))];
    }

    // Os itens da cópia substituem os do formulário: os dados da inscrição depois dela são os dos outros formulários da inscrição e os dela.
    private HashSet<string> DaInscricaoDepois()
    {
        HashSet<string> depois = configuracao.DadosDaInscricaoSem(existente);
        depois.UnionWith(daCopia);
        return depois;
    }
}
