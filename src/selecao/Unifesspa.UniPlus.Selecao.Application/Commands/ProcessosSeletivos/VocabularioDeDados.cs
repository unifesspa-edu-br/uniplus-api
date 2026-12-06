namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Enums;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Leitura do catálogo de dados do candidato pela Seleção: o tipo de domínio de cada dado para o
/// validador de predicado, e os valores que uma condição pode citar quando a fonte não é o catálogo
/// — os que o processo oferece, ou as UFs e os municípios do Geo (ADR-0136). Decide pela fonte dos
/// valores declarada no catálogo, nunca pelo código do dado.
/// </summary>
internal static class VocabularioDeDados
{
    /// <summary>
    /// O tipo de domínio do dado: estático quando os valores estão no catálogo, inclusive os tipos de
    /// deficiência, que o catálogo entrega como valores do dado; dinâmico quando vêm
    /// do processo (opções declaradas, modalidades ofertadas ou municípios do FADA) ou do
    /// Geo (UF e município de residência); <see langword="null"/> para dado fora do vocabulário
    /// avaliável, como texto, data e endereço.
    /// </summary>
    public static TipoDominioDado? Classificar(DadoCandidatoView dado)
    {
        ArgumentNullException.ThrowIfNull(dado);

        return dado switch
        {
            { DominioValor: TipoDoDado.SimOuNao } => TipoDominioDado.Booleano,
            { DominioValor: TipoDoDado.Numerico } => TipoDominioDado.Numerico,
            { DominioValor: TipoDoDado.Opcao } => ClassificarCategorico(dado.FonteValoresValor),
            _ => null,
        };
    }

    private static TipoDominioDado? ClassificarCategorico(FonteValoresDado? fonteValores) => fonteValores switch
    {
        FonteValoresDado.Catalogo or FonteValoresDado.TiposDeDeficiencia => TipoDominioDado.CategoricoEstatico,
        FonteValoresDado.OpcoesDoProcesso or FonteValoresDado.Modalidade or FonteValoresDado.MunicipiosDoFada
            or FonteValoresDado.MunicipiosProvaPresencial or FonteValoresDado.UnidadesFederativas or FonteValoresDado.Municipios => TipoDominioDado.CategoricoDinamico,
        _ => null,
    };

    /// <summary>
    /// O vocabulário que o validador de predicado usa: o descritor de cada dado avaliável do
    /// catálogo, por código. Texto, data e endereço ficam de fora.
    /// </summary>
    public static Dictionary<string, DescritorDadoCandidato> Descritores(IEnumerable<DadoCandidatoView> catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);

        return catalogo
            .Select(static dado => Classificar(dado) is { } tipo ? DescritorDadoCandidato.Criar(dado.Codigo, tipo, dado.ValoresDominio) : null)
            .Where(static descritor => descritor is { IsSuccess: true })
            .Select(static descritor => descritor!.Value!)
            .ToDictionary(static descritor => descritor.Codigo, StringComparer.Ordinal);
    }

    /// <summary>
    /// O dado como as regras do formulário o conferem contra o catálogo; os valores com o estado de
    /// cada um, ou os códigos do domínio, ativos, quando o catálogo não traz a descrição por valor.
    /// </summary>
    public static DadoDoCatalogo ParaRegras(DadoCandidatoView dado)
    {
        ArgumentNullException.ThrowIfNull(dado);
        return new DadoDoCatalogo(
            dado.Codigo, dado.Nome, dado.DominioValor, dado.CardinalidadeValor, dado.OrigemValor, dado.Binding, dado.FonteValoresValor, dado.EscopoValor, dado.Ativo,
            dado.ValoresDominioDeclarados is { } declarados
                ? [.. declarados.Select(static v => new ValorDoCatalogo(v.Codigo, v.Descricao, v.Ativo))]
                : [.. (dado.ValoresDominio ?? []).Select(static v => new ValorDoCatalogo(v, null, Ativo: true))],
            dado.ProtecaoAprovada);
    }

    /// <summary>Como o dado se apresenta quando o formulário o cita sem perguntar: o nome e o tipo de campo que o domínio admite.</summary>
    public static ApresentacaoDoDado Apresentacao(DadoCandidatoView dado)
    {
        ArgumentNullException.ThrowIfNull(dado);
        return ApresentacaoDoDado.DoCatalogo(dado.Codigo, dado.Nome, dado.DominioValor, dado.CardinalidadeValor, dado.FonteValoresValor);
    }

    /// <summary>O catálogo como as regras do formulário o conferem, por código.</summary>
    public static Dictionary<string, DadoDoCatalogo> ParaRegras(IEnumerable<DadoCandidatoView> catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        return catalogo.ToDictionary(static f => f.Codigo, ParaRegras, StringComparer.Ordinal);
    }

    /// <summary>Se o vínculo é de dado que o sistema calcula de atributos do candidato, como a faixa etária.</summary>
    public static bool CalculadoDeAtributo(string binding) => VinculoDeDado.Usa(binding, MecanismoDoVinculo.AtributoCandidato);

    /// <summary>Se o vínculo é de dado que a classificação produz, como o grupo em que o candidato foi convocado.</summary>
    public static bool ProduzidoPelaClassificacao(string binding) => VinculoDeDado.Usa(binding, MecanismoDoVinculo.Classificacao);

    /// <summary>Os dados citáveis pelo termo, incluindo os derivados resolvidos e os produzidos pela classificação.</summary>
    public static HashSet<string> DadosQueOTermoPodeCitar(ProcessoSeletivo processo, ContextoDoCatalogo contexto, HashSet<string> universo) =>
        new(universo.Concat(DerivadosDoSistemaResolvidos(processo, universo))
            .Concat(contexto.Dados.Values.Where(static dado => ProduzidoPelaClassificacao(dado.Binding))
                .Select(static dado => dado.Codigo)), StringComparer.Ordinal);

    /// <summary>O dado de membro de cada agregado sobre grupo repetível do catálogo, pelo código do agregado.</summary>
    public static Dictionary<string, string> MembroPorAgregado(IEnumerable<DadoCandidatoView> catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        return catalogo
            .Select(static f => (f.Codigo, Membro: VinculoDeDado.Nomeado(f.Binding, MecanismoDoVinculo.ResumoDeGrupo)))
            .Where(static a => a.Membro is not null)
            .ToDictionary(static a => a.Codigo, static a => a.Membro!, StringComparer.Ordinal);
    }

    /// <summary>
    /// Os dados que o processo resolve para um candidato — o universo contra o qual um gatilho é
    /// conferido.
    /// </summary>
    /// <remarks>
    /// São cinco conjuntos, e omitir qualquer um recusa configuração legítima: o que o processo
    /// coleta nos formulários; o que ele deriva por regra, declarada nele ou definida pela oferta de
    /// vagas (a modalidade de concorrência); o agregado cujo dado de membro é campo de um grupo do processo; o que o
    /// sistema calcula de atributos do candidato (faixa etária, renda per capita) — o que declara
    /// dependências, só quando o processo coleta todas elas, porque sem a data de nascimento a faixa
    /// etária nunca se resolve; e o que a classificação produz (o grupo em que o candidato foi
    /// convocado). Os dois últimos nunca aparecem nas regras de derivação do processo.
    /// </remarks>
    public static HashSet<string> QueOProcessoResolve(ProcessoSeletivo processo, IEnumerable<DadoCandidatoView> catalogo)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(catalogo);

        List<DadoCandidatoView> dados = [.. catalogo];
        HashSet<string> coletados = new(processo.DadosColetados.Select(static f => f.DadoCodigo), StringComparer.Ordinal);
        return new(
            coletados
                .Concat(processo.DerivacoesEfetivas().Select(static r => r.CodigoDado))
                .Concat(AgregadosSobreCamposDeGrupo(processo, dados))
                .Concat(CalculadosEProduzidosQueOSistemaResolve(processo, dados, coletados)),
            StringComparer.Ordinal);
    }

    /// <summary>Os agregados cujo dado de membro é campo de um grupo do processo.</summary>
    private static IEnumerable<string> AgregadosSobreCamposDeGrupo(ProcessoSeletivo processo, IEnumerable<DadoCandidatoView> dados)
    {
        HashSet<string> camposDeGrupo = new(
            processo.GruposColetados.SelectMany(static g => g.Subitens).Select(static s => s.DadoCodigo), StringComparer.Ordinal);
        return MembroPorAgregado(dados).Where(a => camposDeGrupo.Contains(a.Value)).Select(static a => a.Key);
    }

    /// <summary>
    /// Os dados que o sistema calcula de atributos do candidato, só quando o processo coleta todas as
    /// dependências deles, e os que a classificação produz.
    /// </summary>
    private static IEnumerable<string> CalculadosEProduzidosQueOSistemaResolve(ProcessoSeletivo processo, IEnumerable<DadoCandidatoView> dados, IReadOnlySet<string> coletados)
    {
        HashSet<string> resolvidos = new(DerivadosDoSistemaResolvidos(processo, coletados.Concat(processo.DerivacoesEfetivas().Select(static r => r.CodigoDado)).ToHashSet(StringComparer.Ordinal)), StringComparer.Ordinal);
        return dados
            .Where(f => f.Binding is { } binding
                && ((CalculadoDeAtributo(binding) && (!DerivadosDoSistema.Dependencias.ContainsKey(f.Codigo) || resolvidos.Contains(f.Codigo))) || ProduzidoPelaClassificacao(binding)))
            .Select(static f => f.Codigo);
    }

    /// <summary>
    /// Os derivados do sistema que o processo resolve com os dados coletados dados: os que têm todas
    /// as dependências declaradas (<see cref="DerivadosDoSistema"/>) entre eles.
    /// </summary>
    public static IEnumerable<string> DerivadosDoSistemaResolvidos(ProcessoSeletivo processo, IReadOnlySet<string> conhecidos)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(conhecidos);
        return DerivadosDoSistema.Dependencias.Keys
            .Where(dado => processo.OpcoesDeCurso.Numero == 2 || !DerivadosDoSistema.CalculadosPorOpcaoDeCurso.Contains(dado))
            .Where(dado => DerivadosDoSistema.PodeSerCalculado(dado, conhecidos.Contains));
    }

    /// <summary>Os dados do catálogo cujos valores são as modalidades que o processo oferta.</summary>
    public static DadosDeModalidade ComValoresDeModalidade(IEnumerable<DadoCandidatoView> catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        DadoCandidatoView[] dados = [.. catalogo];
        return new DadosDeModalidade(
            dados.Where(static f => f.FonteValoresValor == FonteValoresDado.Modalidade).Select(static f => f.Codigo),
            MembroPorAgregado(dados),
            dados.DistinctBy(static f => f.Codigo, StringComparer.Ordinal).ToDictionary(static f => f.Codigo, static f => f.Nome, StringComparer.Ordinal));
    }

    /// <summary>O tipo de fase em que o catálogo situa cada dado, base da fase efetiva do dado no processo.</summary>
    public static Dictionary<string, string> PontoResolucaoPorDado(IEnumerable<DadoCandidatoView> catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        return catalogo.ToDictionary(static f => f.Codigo, static f => f.PontoResolucao, StringComparer.Ordinal);
    }

    /// <summary>De onde vêm as opções do dado quando ele é coletado pelo processo.</summary>
    public static OrigemValoresColeta OrigemValores(DadoCandidatoView dado)
    {
        ArgumentNullException.ThrowIfNull(dado);
        return dado switch
        {
            { DominioValor: TipoDoDado.Opcao, FonteValoresValor: FonteValoresDado.OpcoesDoProcesso } => OrigemValoresColeta.OpcoesDoProcesso,
            { DominioValor: TipoDoDado.Opcao, FonteValoresValor: FonteValoresDado.MunicipiosDoFada } => OrigemValoresColeta.MunicipiosDoFada,
            { DominioValor: TipoDoDado.Opcao, FonteValoresValor: FonteValoresDado.MunicipiosProvaPresencial } => OrigemValoresColeta.MunicipiosDaProvaPresencial,
            { DominioValor: TipoDoDado.Opcao, FonteValoresValor: FonteValoresDado.UnidadesFederativas } => OrigemValoresColeta.UnidadesFederativas,
            _ => OrigemValoresColeta.Catalogo,
        };
    }

    /// <summary>O que o item do formulário copia do dado no catálogo, uma só montagem para a escrita e para a reconferência.</summary>
    public static CopiaDoItemNoCatalogo CopiaNoCatalogo(DadoCandidatoView dado)
    {
        ArgumentNullException.ThrowIfNull(dado);
        return new(
            OrigemValores(dado), dado.Formato?.Codigo, dado.ClassificacaoProtecao.Codigo, dado.HipoteseLegal.Codigo, dado.FinalidadeTratamento, dado.Descricao, dado.ComponenteExibicao?.Codigo);
    }

    /// <summary>Indica que as opções do dado são as que o processo declara.</summary>
    public static bool OpcoesDoProcesso(DadoCandidatoView dado) =>
        OrigemValores(dado) == OrigemValoresColeta.OpcoesDoProcesso;

    /// <summary>
    /// O domínio de cada dado categórico dinâmico do catálogo neste processo: as opções que o
    /// processo declara, as modalidades que ele oferta, os municípios do FADA e da prova presencial ou, nos
    /// derivados de residência, as UFs e os municípios do Geo. Uma condição que cite o dado é
    /// validada contra esse conjunto, nunca contra um catálogo global. O agregado sobre grupo
    /// repetível não tem opções próprias: as do processo são as do dado de membro.
    /// </summary>
    public static Dictionary<string, DominioDeValores> DominiosDinamicos(
        ProcessoSeletivo processo, IEnumerable<DadoCandidatoView> catalogo, IReadOnlyDictionary<string, string>? descricoesDasModalidades = null)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(catalogo);

        return catalogo
            .Select(dado => (dado.Codigo, Dominio: DominioDinamico(processo, dado, descricoesDasModalidades)))
            .Where(static dado => dado.Dominio is not null)
            .ToDictionary(static dado => dado.Codigo, static dado => dado.Dominio!, StringComparer.Ordinal);
    }

    private static DominioDeValores? DominioDinamico(ProcessoSeletivo processo, DadoCandidatoView dado, IReadOnlyDictionary<string, string>? descricoesDasModalidades) =>
        dado.DominioValor != TipoDoDado.Opcao
            ? null
            : dado.FonteValoresValor switch
            {
                FonteValoresDado.OpcoesDoProcesso => OpcoesDeclaradasPeloProcesso(processo, dado),
                FonteValoresDado.Modalidade => DominioDeValores.OfertadoPeloProcesso(processo.DistribuicaoVagas.SelectMany(static d => d.Modalidades).Select(static m => m.Codigo), descricoesDasModalidades),
                FonteValoresDado.MunicipiosDoFada or FonteValoresDado.MunicipiosProvaPresencial => DominioDosMunicipios(processo, dado.FonteValoresValor),
                FonteValoresDado.UnidadesFederativas => DominioDeValores.Enumerado(ReferenciaCidadeGeo.Ufs),

                // Os municípios vêm do Geo, que o servidor não enumera: a condição cita um código
                // IBGE conferido só pela forma, como toda referência de cidade (ADR-0090).
                FonteValoresDado.Municipios => DominioDeValores.PorFormato(ReferenciaCidadeGeo.EhCodigoMunicipioValido),
                _ => null,
            };

    private static DominioDeValores DominioDosMunicipios(ProcessoSeletivo processo, FonteValoresDado? fonte) =>
        DominioDeValores.OfertadoPeloProcesso(fonte == FonteValoresDado.MunicipiosDoFada
            ? MunicipiosDoFada(processo).Select(static m => m.CodigoIbge)
            : (processo.ProvaPresencial?.Municipios ?? []).Select(static m => m.CodigoIbge));

    private static DominioDeValores OpcoesDeclaradasPeloProcesso(ProcessoSeletivo processo, DadoCandidatoView dado) =>
        DominioDeValores.OfertadoPeloProcesso(
            processo.OpcoesDoProcesso(VinculoDeDado.Nomeado(dado.Binding, MecanismoDoVinculo.ResumoDeGrupo) ?? dado.Codigo).Select(static o => o.Codigo));

    /// <summary>
    /// Os municípios da área do FADA que o processo configurou, em ordem alfabética de
    /// nome (sem distinguir acento nem caixa, para "Água Azul do Norte" vir antes de "Marabá");
    /// vazio quando o processo não tem FADA.
    /// </summary>
    public static IReadOnlyList<MunicipioDoFada> MunicipiosDoFada(ProcessoSeletivo processo)
    {
        ArgumentNullException.ThrowIfNull(processo);
        return [.. (processo.Fada?.Municipios ?? [])
            .OrderBy(static m => OrdemAlfabetica.Chave(m.Nome), StringComparer.Ordinal)
            .ThenBy(static m => m.Nome, StringComparer.Ordinal)
            .ThenBy(static m => m.CodigoIbge, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Os valores do catálogo que o processo congela para o dado: os ativos e os desativados que
    /// uma condição do processo já cita, porque desativar recusa só vínculo novo (ADR-0136). A
    /// mesma regra serve às opções do candidato e ao metadado do dado no edital.
    /// </summary>
    public static IReadOnlyList<DadoValorDominioViewItem> ValoresVigentes(
        DadoCandidatoView dado, IReadOnlySet<(string Dado, string Valor)> valoresCitados)
    {
        ArgumentNullException.ThrowIfNull(dado);
        ArgumentNullException.ThrowIfNull(valoresCitados);
        return [.. (dado.ValoresDominioDeclarados ?? []).Where(v => v.Ativo || valoresCitados.Contains((dado.Codigo, v.Codigo)))];
    }

    /// <summary>
    /// Os códigos que uma regra de derivação do dado pode contribuir no processo: os valores do
    /// domínio dinâmico enumerado, ou todos os valores do catálogo. Nulo quando a fonte não é
    /// enumerável pelo servidor. O valor desativado pertence ao domínio: quem o recusa como vínculo
    /// novo, com o motivo certo, é a conferência de vínculo novo.
    /// </summary>
    public static IReadOnlyCollection<string>? DominioDeContribuicao(
        DadoCandidatoView dado,
        IReadOnlyDictionary<string, DominioDeValores> dominiosDinamicos)
    {
        ArgumentNullException.ThrowIfNull(dado);
        ArgumentNullException.ThrowIfNull(dominiosDinamicos);

        if (dominiosDinamicos.TryGetValue(dado.Codigo, out DominioDeValores? dinamico))
        {
            return dinamico.Valores;
        }

        return dado.FonteValoresValor is FonteValoresDado.Catalogo or FonteValoresDado.TiposDeDeficiencia
            ? [.. (dado.ValoresDominioDeclarados ?? []).Select(static v => v.Codigo)]
            : null;
    }
}
