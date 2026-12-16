namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê e aplica ao processo as partes do documento usadas pela retificação.</summary>
public sealed class AplicacaoDoDocumentoDaRetificacao(LeituraDasExigenciasDaRetificacao leitura, LeituraDasInclusoesDaRetificacao leituraDasInclusoes)
{
    internal async Task<Result<DocumentoAplicado>> AplicarAsync(DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase,
        ProcessoSeletivo processo, InstanteDoComando instante, CancellationToken cancellationToken, ConfiguracaoPublicada? basePublicada = null)
    {
        IReadOnlyList<MotivoComLugar> motivosQueSaem = basePublicada is not null && documento.Alteracoes.MudamOsMotivos
            ? MotivosQueSaem(documento, versaoBase, processo, basePublicada) : [];
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        PlanoDaRetificacao plano = PlanoLidoDoDocumento(documento, configuracao, motivosQueSaem);
        IReadOnlyList<MotivoNoDocumento> publicados = PublicadosDe(versaoBase);
        if (!PrecisaLerOsCadastros(documento, publicados))
            return await AplicarSemInclusoesAsync(documento, versaoBase, processo, configuracao, plano, instante, cancellationToken).ConfigureAwait(false);
        Result<InclusoesDaRetificacaoLidas> lidas = await leituraDasInclusoes.LerAsync(documento.Declaracoes, configuracao, instante, cancellationToken, VersaoConfiguracao.NumeroDaSucessora(versaoBase.NumeroVersao), documento.Alteracoes.MudamAsExigencias, publicados).ConfigureAwait(false);
        if (lidas.IsFailure) return Result<DocumentoAplicado>.Failure(lidas.Error!);
        plano = PlanoComModalidades(plano, documento, configuracao, lidas.Value!.Cadastros);
        return await AplicarComInclusoesAsync(documento, versaoBase, processo, plano, lidas.Value!, instante, cancellationToken).ConfigureAwait(false);
    }

    private static bool PrecisaLerOsCadastros(DocumentoDaRetificacao documento, IReadOnlyList<MotivoNoDocumento> publicados) =>
        documento.Alteracoes.IncluemPartes || documento.Alteracoes.MudamAsModalidadesDasBancasMantidas
        || MudancaNosMotivos.Separar(publicados, documento.Declaracoes.MotivosDeDecisao).Incluidos.Count > 0;

    private static PlanoDaRetificacao PlanoComModalidades(PlanoDaRetificacao plano, DocumentoDaRetificacao documento,
        ConfiguracaoDeclarada configuracao, CadastrosCitadosNoDocumento cadastros) =>
        plano with { BancasMantidas = BancasMantidasNaRetificacao.AcrescentarModalidades(plano.BancasMantidas!, documento.Declaracoes, configuracao, documento.Alteracoes, cadastros) };

    private static PlanoDaRetificacao PlanoLidoDoDocumento(DocumentoDaRetificacao documento, ConfiguracaoDeclarada configuracao,
        IReadOnlyList<MotivoComLugar> motivosQueSaem) =>
        PlanoDaRetificacao.DosPeriodos(documento.Periodos.SomenteDasPartesDe(configuracao)) with
        {
            MotivosQueSaem = motivosQueSaem,
            BancasMantidas = BancasMantidasNaRetificacao.Ler(documento.Declaracoes, configuracao, documento.Alteracoes),
            BancasResponsaveisDosProdutos = BancasResponsaveisDosProdutosNaRetificacao.Ler(documento.Declaracoes, configuracao, documento.Alteracoes),
        };

    internal IReadOnlyList<MotivoComLugar> MotivosQueSaem(DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase,
        ProcessoSeletivo processo, ConfiguracaoPublicada basePublicada)
    {
        IReadOnlyList<MotivoNoDocumento> publicados = PublicadosDe(versaoBase);
        return MudancaNosMotivos.Apurar(publicados, documento.Declaracoes.MotivosDeDecisao, processo.Declaracao(), basePublicada).Retirados;
    }

    private async Task<Result<DocumentoAplicado>> AplicarSemInclusoesAsync(DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase,
        ProcessoSeletivo processo, ConfiguracaoDeclarada configuracao, PlanoDaRetificacao plano, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        if (!documento.Alteracoes.MudamAsExigencias) return AplicarPeriodos(processo, configuracao, plano, documento, versaoBase);
        Result<ExigenciasDaRetificacaoLidas> lidas = await leitura.LerAsync(documento, versaoBase, processo, configuracao, instante, cancellationToken).ConfigureAwait(false);
        if (lidas.IsFailure) return Result<DocumentoAplicado>.Failure(lidas.Error!);
        return AplicarPlano(processo, plano with { Exigencias = lidas.Value!.Exigencias.Exigencias }, lidas.Value.Exigencias.Origem, lidas.Value.Alteracoes, documento, versaoBase);
    }

    private async Task<Result<DocumentoAplicado>> AplicarComInclusoesAsync(DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase,
        ProcessoSeletivo processo, PlanoDaRetificacao plano, InclusoesDaRetificacaoLidas lidas,
        InstanteDoComando instante, CancellationToken cancellationToken)
    {
        InclusoesLidas inclusoes = lidas.Inclusoes;
        ConfiguracaoDeclarada ampliada = processo.Declaracao().ComPartesIncluidas(inclusoes.Fases, inclusoes.Etapas, inclusoes);
        if (!documento.Alteracoes.MudamAsExigencias)
            return AplicarPlano(processo, plano with { Inclusoes = inclusoes }, OrigemNoDocumento.Reunir([inclusoes.Origem, ExigenciasDaRetificacao.OrigemDasPosicoes(documento.Declaracoes, ampliada)]), documento.Alteracoes, documento, versaoBase);
        Result<ExigenciasDaRetificacaoLidas> exigencias = await leitura.LerAsync(documento, versaoBase, processo, ampliada, instante, cancellationToken, lidas.Cadastros).ConfigureAwait(false);
        if (exigencias.IsFailure) return Result<DocumentoAplicado>.Failure(exigencias.Error!);
        return AplicarPlano(processo, plano with { Exigencias = exigencias.Value!.Exigencias.Exigencias, Inclusoes = inclusoes },
            OrigemNoDocumento.Reunir([inclusoes.Origem, exigencias.Value.Exigencias.Origem]), exigencias.Value.Alteracoes, documento, versaoBase);
    }

    private Result<DocumentoAplicado> AplicarPlano(ProcessoSeletivo processo, PlanoDaRetificacao plano, OrigemNoDocumento origem, AlteracoesDoDocumento alteracoes, DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase)
    {
        (EtapaNoDocumento Etapa, ParteLida<PredicadoDnf> Lida)[] condicoes = LerCondicoes(processo, alteracoes, documento);
        FieldError[] erros = [.. condicoes.SelectMany(par => par.Lida.Recusas.Select(erro => erro with { Field = PonteiroNoDocumento.Converter($"etapas[{par.Etapa.PosicaoNoDocumento}].{erro.Field}", OrigemNoDocumento.Identidade) }))];
        ManifestacaoLida manifestacao = LerManifestacao(documento);
        IReadOnlyList<MotivoNoDocumento> publicados = PublicadosDe(versaoBase);
        Result aplicada = processo.AplicarDocumentoDaRetificacao(plano with { Manifestacao = manifestacao.Valor });
        if (aplicada.IsFailure) return Result<DocumentoAplicado>.ValidationFailure([.. erros, .. aplicada.Errors]);
        AplicarCondicoes(processo, condicoes);
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        OrigemNoDocumento origemDasBancas = OrigemDasBancasDaRetificacao.Das(documento.Declaracoes, configuracao, plano.Inclusoes?.BancasIncluidas, plano.BancasMantidas);
        OrigemNoDocumento origemDosMotivos = OrigemDosMotivosDaRetificacao.Das(documento.Declaracoes, configuracao,
            publicados, (plano.Inclusoes?.PosicoesDosMotivosAdotados ?? []).ToHashSet());
        OrigemNoDocumento reunida = OrigemNoDocumento.Reunir([origem, manifestacao.Origem, origemDasBancas, origemDosMotivos]);
        reunida = RegistrarRecusas(reunida, configuracao, condicoes);
        return Result<DocumentoAplicado>.Success(new(reunida, alteracoes, plano.Inclusoes?.Motivos ?? [], plano.MotivosQueSaem));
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
        DeclaracoesDoDocumentoLidas.De(leitura.Comparacao.Projetar(versaoBase)).MotivosDeDecisao;

    private Result<DocumentoAplicado> AplicarPeriodos(ProcessoSeletivo processo, ConfiguracaoDeclarada configuracao, PlanoDaRetificacao plano, DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase)
    {
        return AplicarPlano(processo, plano,
            ExigenciasDaRetificacao.OrigemDasPosicoes(documento.Declaracoes, configuracao), documento.Alteracoes, documento, versaoBase);
    }
    private static ManifestacaoLida LerManifestacao(DocumentoDaRetificacao documento) => documento.Alteracoes.MudaAManifestacao
        ? ManifestacaoDaRetificacao.Ler(documento.Declaracoes)
        : new(null, OrigemNoDocumento.Identidade);
}

internal sealed record DocumentoAplicado(OrigemNoDocumento Origem, AlteracoesDoDocumento Alteracoes, IReadOnlyList<MotivoEscolhidoComOrigem> MotivosNovos, IReadOnlyList<MotivoComLugar> MotivosQueSaem);
