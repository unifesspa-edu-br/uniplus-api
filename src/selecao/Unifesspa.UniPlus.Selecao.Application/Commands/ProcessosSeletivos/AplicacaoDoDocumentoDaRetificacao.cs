namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê e aplica ao processo as partes do documento usadas pela retificação.</summary>
public sealed class AplicacaoDoDocumentoDaRetificacao(LeituraDasExigenciasDaRetificacao leitura, LeituraDasInclusoesDaRetificacao leituraDasInclusoes, ReinclusoesDaRetificacao reinclusoes, ComparacaoComAVersaoBase comparacao)
{
    internal async Task<Result<DocumentoAplicado>> AplicarAsync(DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase,
        ProcessoSeletivo processo, InstanteDoComando instante, CancellationToken cancellationToken, ConfiguracaoPublicada? basePublicada = null)
    {
        Result<ReinclusoesLidas> reincluidas = await reinclusoes.LerAsync(documento, versaoBase, processo.Id, cancellationToken).ConfigureAwait(false);
        if (reincluidas.IsFailure) return Result<DocumentoAplicado>.Failure(reincluidas.Error!);
        documento = reincluidas.Value!.Documento;
        IReadOnlyList<MotivoComLugar> motivosQueSaem = basePublicada is not null && (documento.Alteracoes.MudamOsMotivos || documento.Alteracoes.HaLugaresRetirados)
            ? MotivosQueSaem(documento, versaoBase, processo, basePublicada) : [];
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        PlanoDaRetificacao plano = PlanoLidoDoDocumento(documento, configuracao, motivosQueSaem, versaoBase.NumeroVersao);
        IReadOnlyList<MotivoNoDocumento> publicados = PublicadosDe(versaoBase);
        if (!documento.Alteracoes.MudaAUnidadeDasBancas && !PrecisaLerOsCadastros(documento, publicados))
            return await AplicarSemInclusoesAsync(reincluidas.Value!, versaoBase, processo, configuracao, plano, instante, cancellationToken).ConfigureAwait(false);
        return await LerEAplicarInclusoesAsync(reincluidas.Value!, versaoBase, processo, configuracao, plano, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<DocumentoAplicado>> LerEAplicarInclusoesAsync(ReinclusoesLidas reincluidas, VersaoConfiguracao versaoBase, ProcessoSeletivo processo, ConfiguracaoDeclarada configuracao, PlanoDaRetificacao plano, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        DocumentoDaRetificacao documento = reincluidas.Documento;
        IReadOnlyList<MotivoNoDocumento> publicados = PublicadosDe(versaoBase);
        Result<InclusoesDaRetificacaoLidas> lidas = await leituraDasInclusoes.LerAsync(documento.Declaracoes, configuracao, instante, cancellationToken, plano, documento.Alteracoes.MudamAsExigencias, publicados).ConfigureAwait(false);
        if (lidas.IsFailure) return Result<DocumentoAplicado>.Failure(lidas.Error!);
        plano = PlanoComModalidades(plano, documento, configuracao, lidas.Value!.Cadastros);
        return await AplicarComInclusoesAsync(reincluidas, versaoBase, processo, plano, lidas.Value!, instante, cancellationToken).ConfigureAwait(false);
    }

    private static bool PrecisaLerOsCadastros(DocumentoDaRetificacao documento, IReadOnlyList<MotivoNoDocumento> publicados) =>
        documento.Alteracoes.IncluemPartes || documento.Alteracoes.MudamAFaseDasEtapas || documento.Alteracoes.MudamAsModalidadesDasBancasMantidas
        || documento.Alteracoes.MudaOPreenchimento || documento.Alteracoes.MudaAOrdemDeAlocacao
        || MudancaNosMotivos.Separar(publicados, documento.Declaracoes.MotivosDeDecisao).Incluidos.Count > 0;

    private static PlanoDaRetificacao PlanoComModalidades(PlanoDaRetificacao plano, DocumentoDaRetificacao documento,
        ConfiguracaoDeclarada configuracao, CadastrosCitadosNoDocumento cadastros) =>
        plano with { BancasMantidas = BancasMantidasNaRetificacao.AcrescentarModalidades(plano.BancasMantidas!, documento.Declaracoes, configuracao, documento.Alteracoes, cadastros) };

    private static PlanoDaRetificacao PlanoLidoDoDocumento(DocumentoDaRetificacao documento, ConfiguracaoDeclarada configuracao,
        IReadOnlyList<MotivoComLugar> motivosQueSaem, int numeroDaVersaoBase) =>
        PlanoDaRetificacao.DosPeriodos(documento.Periodos.SomenteDasPartesDe(configuracao)) with
        {
            MotivosQueSaem = motivosQueSaem,
            NumeroDaVersaoNova = VersaoConfiguracao.NumeroDaSucessora(numeroDaVersaoBase),
            MudaOTipoDeAtoDeReferenciaDaAnalise = documento.Alteracoes.Itens.Any(item => item.Ponteiro == "/identificacao/tipoDeAtoDeReferenciaDaAnalise"),
            TipoDeAtoDeReferenciaDaAnalise = documento.Declaracoes.Identificacao.TipoDeAtoDeReferenciaDaAnalise,
            BancasRetiradas = documento.BancasRetiradas,
            Cronograma = new CronogramaRetificado(documento.Alteracoes, configuracao),
            BancasMantidas = BancasMantidasNaRetificacao.Ler(documento.Declaracoes, configuracao, documento.Alteracoes),
            BancasResponsaveisDosProdutos = BancasResponsaveisDosProdutosNaRetificacao.Ler(documento.Declaracoes, configuracao, documento.Alteracoes),
            AssinantesDasFases = AssinantesDasFasesNaRetificacao.Ler(documento.Declaracoes, configuracao, documento.Alteracoes),
            Formularios = documento.Alteracoes.MudamOsFormularios ? FormulariosDaRetificacao.De(documento.Declaracoes, configuracao) : null,
        };

    internal IReadOnlyList<MotivoComLugar> MotivosQueSaem(DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase,
        ProcessoSeletivo processo, ConfiguracaoPublicada basePublicada)
    {
        IReadOnlyList<MotivoNoDocumento> publicados = PublicadosDe(versaoBase);
        MudancaNosMotivos mudanca = MudancaNosMotivos.Apurar(publicados, documento.Declaracoes.MotivosDeDecisao, processo.Declaracao(), basePublicada, documento.Alteracoes);
        return [.. mudanca.Retirados, .. mudanca.DoLugarRetirado];
    }

    private async Task<Result<DocumentoAplicado>> AplicarSemInclusoesAsync(ReinclusoesLidas reincluidas, VersaoConfiguracao versaoBase,
        ProcessoSeletivo processo, ConfiguracaoDeclarada configuracao, PlanoDaRetificacao plano, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        DocumentoDaRetificacao documento = reincluidas.Documento;
        if (!documento.Alteracoes.MudamAsExigencias) return AplicarPeriodos(processo, configuracao, plano, documento, versaoBase);
        Result<ExigenciasLidas> lidas = await leitura.LerAsync(documento, configuracao, reincluidas.Exigencias, instante, cancellationToken).ConfigureAwait(false);
        if (lidas.IsFailure) return Result<DocumentoAplicado>.Failure(lidas.Error!);
        return AplicarPlano(processo, plano with { Exigencias = lidas.Value!.Exigencias }, lidas.Value.Origem, documento, versaoBase);
    }

    private async Task<Result<DocumentoAplicado>> AplicarComInclusoesAsync(ReinclusoesLidas reincluidas, VersaoConfiguracao versaoBase,
        ProcessoSeletivo processo, PlanoDaRetificacao plano, InclusoesDaRetificacaoLidas lidas,
        InstanteDoComando instante, CancellationToken cancellationToken)
    {
        DocumentoDaRetificacao documento = reincluidas.Documento;
        InclusoesLidas inclusoes = lidas.Inclusoes;
        (plano, OrigemNoDocumento dasVagas) = ComAsRegrasDasVagas(plano, documento, processo, lidas.Cadastros);
        ConfiguracaoDeclarada ampliada = processo.Declaracao().ComPartesIncluidas(inclusoes.Fases, inclusoes.Etapas, inclusoes);
        if (!documento.Alteracoes.MudamAsExigencias)
            return AplicarPlano(processo, plano with { Inclusoes = inclusoes }, OrigemNoDocumento.Reunir([inclusoes.Origem, dasVagas, ExigenciasDaRetificacao.OrigemDasPosicoes(documento.Declaracoes, ampliada)]), documento, versaoBase);
        Result<ExigenciasLidas> exigencias = await leitura.LerAsync(documento, ampliada, reincluidas.Exigencias, instante, cancellationToken, lidas.Cadastros).ConfigureAwait(false);
        if (exigencias.IsFailure) return Result<DocumentoAplicado>.Failure(exigencias.Error!);
        return AplicarPlano(processo, plano with { Exigencias = exigencias.Value!.Exigencias, Inclusoes = inclusoes },
            OrigemNoDocumento.Reunir([inclusoes.Origem, dasVagas, exigencias.Value.Origem]), documento, versaoBase);
    }

    private static (PlanoDaRetificacao Plano, OrigemNoDocumento Origem) ComAsRegrasDasVagas(
        PlanoDaRetificacao plano, DocumentoDaRetificacao documento, ProcessoSeletivo processo, CadastrosCitadosNoDocumento cadastros)
    {
        PreenchimentoLido preenchimento = documento.Alteracoes.MudaOPreenchimento
            ? PreenchimentoDaRetificacao.Ler(documento.Declaracoes, processo.Declaracao(), cadastros) : new(null, []);
        OrdemDeAlocacaoDaRetificacao ordem = documento.Alteracoes.MudaAOrdemDeAlocacao
            ? OrdemDeAlocacaoDaRetificacao.Ler(documento.Declaracoes, cadastros) : OrdemDeAlocacaoDaRetificacao.SemMudanca;
        return (plano with { Preenchimento = preenchimento.Preenchimento, OrdemDeAlocacao = ordem.Regra },
            OrigemNoDocumento.Reunir([ordem.Origem(), preenchimento.Origem()]));
    }

    private Result<DocumentoAplicado> AplicarPlano(ProcessoSeletivo processo, PlanoDaRetificacao plano, OrigemNoDocumento origem, DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase)
    {
        (EtapaNoDocumento Etapa, ParteLida<PredicadoDnf> Lida)[] condicoes = LerCondicoes(processo, documento.Alteracoes, documento);
        FieldError[] erros = [.. condicoes.SelectMany(par => par.Lida.Recusas.Select(erro => erro with { Field = PonteiroNoDocumento.Converter($"etapas[{par.Etapa.PosicaoNoDocumento}].{erro.Field}", OrigemNoDocumento.Identidade) }))];
        ManifestacaoLida manifestacao = LerManifestacao(documento);
        Result aplicada = processo.AplicarDocumentoDaRetificacao(plano with { Manifestacao = manifestacao.Valor });
        if (aplicada.IsFailure) return Result<DocumentoAplicado>.ValidationFailure([.. erros, .. aplicada.Errors]);
        AplicarCondicoes(processo, condicoes);
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        OrigemNoDocumento reunida = ReunirOrigens(origem, manifestacao.Origem, documento, configuracao, plano, versaoBase);
        reunida = RegistrarRecusas(reunida, configuracao, condicoes);
        return Result<DocumentoAplicado>.Success(new(reunida, documento.Alteracoes, plano.Inclusoes?.Motivos ?? [], plano.MotivosQueSaem));
    }

    private OrigemNoDocumento ReunirOrigens(OrigemNoDocumento origem, OrigemNoDocumento daManifestacao, DocumentoDaRetificacao documento,
        ConfiguracaoDeclarada configuracao, PlanoDaRetificacao plano, VersaoConfiguracao versaoBase)
    {
        IReadOnlyList<MotivoNoDocumento> publicados = PublicadosDe(versaoBase);
        OrigemNoDocumento origemDasBancas = OrigemDasBancasDaRetificacao.Das(documento.Declaracoes, configuracao, plano.Inclusoes?.BancasIncluidas, plano.BancasMantidas, origem);
        OrigemNoDocumento origemDasPublicacoes = OrigemDasPublicacoesDaRetificacao.Das(documento.Declaracoes, configuracao, origem);
        OrigemNoDocumento origemDosMotivos = OrigemDosMotivosDaRetificacao.Das(documento.Declaracoes, configuracao,
            publicados, (plano.Inclusoes?.PosicoesDosMotivosAdotados ?? []).ToHashSet());
        OrigemNoDocumento origemDosFormularios = OrigemDosFormulariosDaRetificacao.Das(documento.Declaracoes, configuracao);
        OrigemNoDocumento origemDasListas = OrigemDasListasDaRetificacao.Das(documento.Declaracoes, configuracao, origem);
        return OrigemNoDocumento.Reunir([origem, daManifestacao, origemDasBancas, origemDasPublicacoes, origemDosMotivos, origemDosFormularios, origemDasListas]);
    }

    private static (EtapaNoDocumento Etapa, ParteLida<PredicadoDnf> Lida)[] LerCondicoes(
        ProcessoSeletivo processo, AlteracoesDoDocumento alteracoes, DocumentoDaRetificacao documento)
    {
        HashSet<string> chaves = alteracoes.Itens.Where(AlteracoesAceitasNaRetificacao.CondicaoDoPublicoDaEtapa)
            .Select(static item => item.Chave!).ToHashSet(StringComparer.Ordinal);
        return documento.Declaracoes.Etapas.Where(etapa => chaves.Contains(etapa.Chave) && processo.Etapas.Any(e => e.Chave.Valor == etapa.Chave))
            .Select(etapa => (Etapa: etapa, Lida: CondicoesDoDocumento.Predicado(etapa.CondicaoDoPublico, "condicaoDoPublico"))).ToArray();
    }

    private static void AplicarCondicoes(ProcessoSeletivo processo, (EtapaNoDocumento Etapa, ParteLida<PredicadoDnf> Lida)[] condicoes)
    {
        foreach ((EtapaNoDocumento etapa, ParteLida<PredicadoDnf> lida) in condicoes)
        {
            EtapaProcesso entidade = processo.Etapas.Single(e => e.Chave.Valor == etapa.Chave);
            entidade.DefinirCondicaoDoPublico(lida.Recusas.Count == 0 ? lida.Valor : null);
        }
    }

    private static OrigemNoDocumento RegistrarRecusas(OrigemNoDocumento reunida, ConfiguracaoDeclarada configuracao,
        (EtapaNoDocumento Etapa, ParteLida<PredicadoDnf> Lida)[] condicoes)
    {
        foreach ((EtapaNoDocumento etapa, ParteLida<PredicadoDnf> lida) in condicoes)
        {
            int posicao = configuracao.Avaliacao.Etapas.ToList().FindIndex(e => e.Chave.Valor == etapa.Chave);
            foreach (FieldError erro in lida.Recusas)
                reunida = reunida.ComCondicaoDaEtapaRecusada(posicao, etapa.PosicaoNoDocumento, etapa.Chave,
                    erro with { Field = PonteiroNoDocumento.Converter($"etapas[{etapa.PosicaoNoDocumento}].{erro.Field}", OrigemNoDocumento.Identidade) });
        }
        return reunida;
    }

    private IReadOnlyList<MotivoNoDocumento> PublicadosDe(VersaoConfiguracao versaoBase) =>
        DeclaracoesDoDocumentoLidas.De(comparacao.Projetar(versaoBase)).MotivosDeDecisao;

    private Result<DocumentoAplicado> AplicarPeriodos(ProcessoSeletivo processo, ConfiguracaoDeclarada configuracao, PlanoDaRetificacao plano, DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase)
    {
        return AplicarPlano(processo, plano,
            ExigenciasDaRetificacao.OrigemDasPosicoes(documento.Declaracoes, configuracao), documento, versaoBase);
    }
    private static ManifestacaoLida LerManifestacao(DocumentoDaRetificacao documento) => documento.Alteracoes.MudaAManifestacao
        ? ManifestacaoDaRetificacao.Ler(documento.Declaracoes)
        : new(null, OrigemNoDocumento.Identidade);
}

internal sealed record DocumentoAplicado(OrigemNoDocumento Origem, AlteracoesDoDocumento Alteracoes, IReadOnlyList<MotivoEscolhidoComOrigem> MotivosNovos, IReadOnlyList<MotivoComLugar> MotivosQueSaem);
