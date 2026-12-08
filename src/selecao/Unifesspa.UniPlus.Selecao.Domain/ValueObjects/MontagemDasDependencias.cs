namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

internal sealed class MontagemDasDependencias
{
    private readonly FormularioProcesso[] _formularios;
    private readonly Dictionary<(TipoDeParteDaConfiguracao, string), ParteDaConfiguracao> _partes = [];
    private readonly HashSet<string> _dadosExistentes = new(StringComparer.Ordinal);
    private readonly List<DependenciaEntrePartes> _dependencias = [];
    private readonly Dictionary<ParteDaConfiguracao, long> _posicoes = [];
    private KeyValuePair<string, IReadOnlyList<string>>[] _derivadosDoSistema = [];

    private MontagemDasDependencias(IEnumerable<FormularioProcesso> formularios) =>
        _formularios = [.. formularios.OrderBy(static f => f.Codigo, CodigoDoFormulario.OrdemOrdinal)];

    internal IReadOnlyCollection<ParteDaConfiguracao> Partes => _partes.Values;
    internal IReadOnlyList<DependenciaEntrePartes> Dependencias => _dependencias;
    internal IReadOnlyDictionary<ParteDaConfiguracao, long> PosicoesDeclaradas => _posicoes;

    internal static MontagemDasDependencias Montar(IReadOnlyCollection<DadoColetado> itens,
        IReadOnlyCollection<ConfiguracaoDerivacaoDado> regras, IReadOnlyCollection<DocumentoExigido> documentos,
        IReadOnlyCollection<FormularioProcesso> formularios, IReadOnlyCollection<TermoExigidoFormulario> termos,
        IReadOnlyCollection<GrupoColetado> grupos)
    {
        MontagemDasDependencias montagem = new(formularios);
        montagem.RegistrarItens(itens, grupos);
        montagem.RegistrarDadosCalculados(itens, regras, documentos, formularios, termos, grupos);
        montagem.LigarItens(itens, grupos);
        montagem.LigarDadosCalculados(regras);
        montagem.LigarExigencias(documentos);
        montagem.LigarSecoes(formularios, itens, grupos);
        montagem.LigarTermos(termos);
        return montagem;
    }

    internal IReadOnlyList<IReadOnlyList<ParteDaConfiguracao>> Ciclos()
    {
        Dictionary<string, ParteDaConfiguracao> porIdentidade = Partes.ToDictionary(static p => p.Identidade, StringComparer.Ordinal);
        ILookup<ParteDaConfiguracao, ParteDaConfiguracao> citacoes = _dependencias.ToLookup(static d => d.Destino, static d => d.Origem);
        Dictionary<string, IReadOnlyCollection<string>> dependencias = Partes.Order(ParteDaConfiguracao.PorTipoECodigo)
            .ToDictionary(static p => p.Identidade, p => (IReadOnlyCollection<string>)[.. citacoes[p]
                .Order(ParteDaConfiguracao.PorTipoECodigo).Select(static c => c.Identidade)], StringComparer.Ordinal);
        return [.. CiclosDoGrafo.Independentes(dependencias).Select(ciclo => (IReadOnlyList<ParteDaConfiguracao>)[.. ciclo.Select(id => porIdentidade[id])])];
    }

    private IEnumerable<(DadoColetado Item, int PosicaoDoFormulario, int Ordem)> ItensNaPosicaoDeColeta(
        IEnumerable<DadoColetado> itens, IEnumerable<GrupoColetado> grupos) =>
        itens.Select(i => (i, PosicaoDoFormulario(i.FormularioId), i.Ordem))
            .Concat(grupos.SelectMany(g => g.Subitens.Select(i => (i, PosicaoDoFormulario(g.FormularioId), g.Ordem))));

    private int PosicaoDoFormulario(Guid? formularioId)
    {
        int posicao = Array.FindIndex(_formularios, f => f.Id == formularioId);
        return posicao >= 0 ? posicao : throw new InvalidOperationException("O campo, o grupo ou o termo não pertence a um formulário do processo.");
    }

    private void RegistrarItens(IEnumerable<DadoColetado> itens, IEnumerable<GrupoColetado> grupos)
    {
        foreach ((DadoColetado item, int formulario, int ordem) in ItensNaPosicaoDeColeta(itens, grupos))
        {
            _dadosExistentes.Add(item.DadoCodigo);
            _posicoes[Parte(TipoDeParteDaConfiguracao.Campo, item.DadoCodigo)] = PosicaoNaColeta.DoItem(formulario, ordem);
            _posicoes[Parte(TipoDeParteDaConfiguracao.Dado, item.DadoCodigo)] = PosicaoNaColeta.DoItem(formulario, ordem);
        }
    }

    private void RegistrarDadosCalculados(IEnumerable<DadoColetado> itens, IEnumerable<ConfiguracaoDerivacaoDado> regras,
        IEnumerable<DocumentoExigido> documentos, IEnumerable<FormularioProcesso> formularios,
        IEnumerable<TermoExigidoFormulario> termos, IEnumerable<GrupoColetado> grupos)
    {
        foreach (ConfiguracaoDerivacaoDado regra in regras)
        {
            _dadosExistentes.Add(regra.CodigoDado);
        }

        HashSet<string> citados = new(DadosCitados(itens, regras, documentos, formularios, termos, grupos), StringComparer.Ordinal);
        _derivadosDoSistema = [.. DerivadosDoSistema.Dependencias
            .Where(d => citados.Contains(d.Key) && d.Value.All(_dadosExistentes.Contains)).OrderBy(static d => d.Key, StringComparer.Ordinal)];
        foreach ((string codigo, _) in _derivadosDoSistema)
        {
            _dadosExistentes.Add(codigo);
        }
    }

    private static IEnumerable<string> DadosCitados(IEnumerable<DadoColetado> itens, IEnumerable<ConfiguracaoDerivacaoDado> regras,
        IEnumerable<DocumentoExigido> documentos, IEnumerable<FormularioProcesso> formularios,
        IEnumerable<TermoExigidoFormulario> termos, IEnumerable<GrupoColetado> grupos) =>
        itens.SelectMany(static i => i.DadosCitados)
            .Concat(grupos.SelectMany(static g => g.DadosCitados.Concat(g.Subitens.SelectMany(static s => s.DadosCitados))))
            .Concat(regras.SelectMany(static r => r.DadosCitados)).Concat(documentos.SelectMany(DadosDasCondicoes))
            .Concat(formularios.SelectMany(static f => f.Paginas).SelectMany(static e => e.DadosCitados))
            .Concat(termos.SelectMany(static t => t.DadosCitados));

    private void LigarItens(IEnumerable<DadoColetado> itens, IEnumerable<GrupoColetado> grupos)
    {
        Dictionary<string, IReadOnlyCollection<string>> regrasDosGrupos = grupos
            .SelectMany(static g => g.Subitens.Select(s => (s.DadoCodigo, g.DadosCitados)))
            .ToDictionary(static p => p.DadoCodigo, static p => p.DadosCitados, StringComparer.Ordinal);
        foreach ((DadoColetado item, _, _) in ItensNaPosicaoDeColeta(itens, grupos))
        {
            ParteDaConfiguracao campo = Parte(TipoDeParteDaConfiguracao.Campo, item.DadoCodigo);
            _dependencias.Add(new(MotivoDaDependencia.InformaDado, campo, Parte(TipoDeParteDaConfiguracao.Dado, item.DadoCodigo)));
            IEnumerable<string> doGrupo = regrasDosGrupos.GetValueOrDefault(item.DadoCodigo) ?? [];
            LigarCitacoes(MotivoDaDependencia.CondicionaExibicao, item.DadosCitados.Concat(doGrupo).Distinct(StringComparer.Ordinal), campo);
        }
    }

    private void LigarDadosCalculados(IEnumerable<ConfiguracaoDerivacaoDado> regras)
    {
        IEnumerable<(string Codigo, IEnumerable<string> Citados)> calculados = regras.Select(static r => (r.CodigoDado, (IEnumerable<string>)r.DadosCitados))
            .Concat(_derivadosDoSistema.Select(static d => (d.Key, (IEnumerable<string>)d.Value)));
        foreach ((string codigo, IEnumerable<string> citados) in calculados)
        {
            LigarCitacoes(MotivoDaDependencia.CalculaDado, citados, Parte(TipoDeParteDaConfiguracao.Dado, codigo));
        }
    }

    private void LigarExigencias(IEnumerable<DocumentoExigido> documentos)
    {
        foreach (DocumentoExigido documento in documentos)
        {
            LigarCitacoes(MotivoDaDependencia.CondicionaExigencia, DadosDasCondicoes(documento),
                Parte(TipoDeParteDaConfiguracao.Exigencia, documento.Id.ToString("N")));
        }
    }

    private void LigarSecoes(IEnumerable<FormularioProcesso> formularios, IEnumerable<DadoColetado> itens, IEnumerable<GrupoColetado> grupos)
    {
        foreach (FormularioProcesso formulario in formularios)
        {
            foreach (PaginaDoFormulario secao in formulario.Paginas.Where(static e => e.Exibicao is not null))
            {
                LigarSecao(formulario, secao, itens, grupos);
            }
        }
    }

    private void LigarSecao(FormularioProcesso formulario, PaginaDoFormulario secao, IEnumerable<DadoColetado> itens, IEnumerable<GrupoColetado> grupos)
    {
        ParteDaConfiguracao parte = Parte(TipoDeParteDaConfiguracao.Secao, CodigoNoFormulario(formulario.Codigo, secao.Codigo));
        _posicoes[parte] = PosicaoNaColeta.DaSecao(PosicaoDoFormulario(formulario.Id), formulario, secao, itens, grupos);
        LigarCitacoes(MotivoDaDependencia.CondicionaExibicao, secao.DadosCitados, parte);
        foreach (DadoColetado campo in CamposDaSecao(formulario, secao, itens, grupos))
        {
            _dependencias.Add(new(MotivoDaDependencia.CondicionaExibicao, parte, Parte(TipoDeParteDaConfiguracao.Campo, campo.DadoCodigo)));
        }
    }

    private static IEnumerable<DadoColetado> CamposDaSecao(FormularioProcesso formulario, PaginaDoFormulario secao,
        IEnumerable<DadoColetado> itens, IEnumerable<GrupoColetado> grupos) =>
        itens.Where(i => i.FormularioId == formulario.Id && string.Equals(i.PaginaCodigo, secao.Codigo, StringComparison.Ordinal))
            .Concat(grupos.Where(g => g.FormularioId == formulario.Id && string.Equals(g.PaginaCodigo, secao.Codigo, StringComparison.Ordinal))
                .SelectMany(static g => g.Subitens));

    private void LigarTermos(IEnumerable<TermoExigidoFormulario> termos)
    {
        foreach (TermoExigidoFormulario termo in termos.Where(static t => t.DadosCitados.Count > 0))
        {
            int posicao = PosicaoDoFormulario(termo.FormularioId);
            ParteDaConfiguracao parte = Parte(TipoDeParteDaConfiguracao.Termo, CodigoNoFormulario(_formularios[posicao].Codigo, termo.Codigo));
            _posicoes[parte] = PosicaoNaColeta.DoTermo(posicao, termo.Ordem);
            LigarCitacoes(MotivoDaDependencia.CondicionaExibicao, termo.DadosCitados, parte);
        }
    }

    private void LigarCitacoes(MotivoDaDependencia motivo, IEnumerable<string> citados, ParteDaConfiguracao dependente)
    {
        foreach (string citado in citados.Where(_dadosExistentes.Contains))
        {
            _dependencias.Add(new(motivo, Parte(TipoDeParteDaConfiguracao.Dado, citado), dependente));
        }
    }

    private ParteDaConfiguracao Parte(TipoDeParteDaConfiguracao tipo, string codigo)
    {
        if (!_partes.TryGetValue((tipo, codigo), out ParteDaConfiguracao? parte))
        {
            parte = new(tipo, codigo);
            _partes.Add((tipo, codigo), parte);
        }

        return parte;
    }

    private static string CodigoNoFormulario(CodigoDoFormulario formulario, string codigo) => $"{formulario.Valor}/{codigo}";

    private static IReadOnlyCollection<string> DadosDasCondicoes(DocumentoExigido documento) =>
        [.. documento.Condicoes.Select(static c => c.Dado).Distinct(StringComparer.Ordinal)];
}
