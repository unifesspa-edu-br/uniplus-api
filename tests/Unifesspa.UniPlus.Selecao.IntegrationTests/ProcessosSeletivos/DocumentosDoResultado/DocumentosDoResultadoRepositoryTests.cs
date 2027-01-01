namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

[Trait("Category", "Integration")]
public sealed class DocumentosDoResultadoRepositoryTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "O documento pedido, obtido para alteração e concluído volta do banco pronto, com os arquivos e as inscrições deles")]
    public async Task Concluir_DepoisDePedir_VoltaProntoComOsArquivos()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid[] pessoas = await cenario.InscreverAsync(contexto, 6);
        CalculoDaClassificacao calculo = await DocumentosDoResultadoDeTeste.CalcularAsync(cenario, contexto, pessoas);
        DocumentoDoResultado pedido = await PedirAsync(contexto, calculo, 'c');

        DocumentoDoResultado concluido = await ConcluirAsync(pedido.Id, pessoas);

        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        DocumentoDoResultado lido = await LerAsync(leitura, pedido.Id);
        lido.Should().BeEquivalentTo(concluido, static opcoes => opcoes.Excluding(static d => d.CreatedAt).Excluding(static d => d.UpdatedAt));
        (lido.Id, lido.Situacao, lido.GeradoEm).Should().Be((pedido.Id, SituacaoDoDocumentoDoResultado.Pronto, DocumentosDoResultadoDeTeste.GeradoEm));
        lido.Arquivos[0].InscricaoIds.Should().Equal(pessoas);
        lido.Arquivos.Select(static arquivo => arquivo.InscricaoIds.Count).Should().Equal(pessoas.Length, pessoas.Length, 0, 0);
    }

    [Fact(DisplayName = "O documento volta do banco com a lista de assinantes do pedido: quem assina, com a conta e o nome, e só a causa de quem ficou de fora")]
    public async Task Obter_DepoisDePedir_TrazOsAssinantes()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        CalculoDaClassificacao calculo = await DocumentosDoResultadoDeTeste.CalcularAsync(cenario, contexto, await cenario.InscreverAsync(contexto, 6));
        DocumentoDoResultado pedido = await PedirAsync(contexto, calculo, 'c');

        DocumentoDoResultado lido = await LerAsync(contexto, pedido.Id);

        lido.Assinantes.Select(static assinante => (assinante.Posicao, assinante.CodigoDaConta, assinante.Nome, assinante.Causa)).Should().Equal(
            (1, null, null, CausaDoAssinantePulado.Inativo), (2, "conta-ficticia-de-breno", "Breno Fictício de Souza", null));
        lido.AssinantesAptos().Should().Equal(DocumentosDoResultadoDeTeste.Assinantes.Aptos);
    }

    [Theory(DisplayName = "Enquanto há um documento em geração ou pronto na lista, outro é recusado, mesmo de outro cálculo e com outros dados")]
    [InlineData(SituacaoDoDocumentoDoResultado.EmGeracao)]
    [InlineData(SituacaoDoDocumentoDoResultado.Pronto)]
    public async Task Adicionar_ComDocumentoQueVale_Recusa(SituacaoDoDocumentoDoResultado situacao)
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid[] pessoas = await cenario.InscreverAsync(contexto, 6);
        CalculoDaClassificacao primeiro = await DocumentosDoResultadoDeTeste.CalcularAsync(cenario, contexto, pessoas);
        CalculoDaClassificacao segundo = await DocumentosDoResultadoDeTeste.CalcularAsync(cenario, contexto, pessoas, numero: 2);
        await DocumentosDoResultadoDeTeste.GravarAsync(contexto, primeiro, 'c', situacao);

        Func<Task> outro = () => PedirAsync(contexto, segundo, 'd');

        (await outro.Should().ThrowAsync<DbUpdateException>()).Which.InnerException.Should().BeOfType<PostgresException>()
            .Which.ConstraintName.Should().Be("ux_documentos_do_resultado_calculo_vigente");
    }

    [Theory(DisplayName = "O documento que já não vale não impede outro com os mesmos dados, e é o novo que a lista devolve")]
    [InlineData(SituacaoDoDocumentoDoResultado.Falhou)]
    [InlineData(SituacaoDoDocumentoDoResultado.Descartado)]
    [InlineData(SituacaoDoDocumentoDoResultado.Substituido)]
    public async Task Adicionar_DepoisDeEncerrado_Aceita(SituacaoDoDocumentoDoResultado situacao)
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid[] pessoas = await cenario.InscreverAsync(contexto, 6);
        CalculoDaClassificacao calculo = await DocumentosDoResultadoDeTeste.CalcularAsync(cenario, contexto, pessoas);
        DocumentoDoResultado encerrado = await DocumentosDoResultadoDeTeste.GravarAsync(contexto, calculo, 'c', situacao, pessoas);
        (await VigenteAsync(contexto, calculo)).Should().BeNull();

        DocumentoDoResultado novo = await PedirAsync(contexto, calculo, 'c');

        (await VigenteAsync(contexto, calculo))!.Id.Should().Be(novo.Id).And.NotBe(encerrado.Id);
    }

    [Fact(DisplayName = "Os dados voltam ao que eram e cada pedido é uma emissão: a anterior é encerrada e gravada antes da nova")]
    public async Task Encerrar_DadosDeAParaBEDeVolta_SoAUltimaVale()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid[] pessoas = await cenario.InscreverAsync(contexto, 6);
        CalculoDaClassificacao calculo = await DocumentosDoResultadoDeTeste.CalcularAsync(cenario, contexto, pessoas);
        DocumentoDoResultado deA = await DocumentosDoResultadoDeTeste.GravarAsync(contexto, calculo, 'a', SituacaoDoDocumentoDoResultado.Pronto, pessoas);

        DocumentoDoResultado deB = await SubstituirAsync(calculo, 'b');
        DocumentoDoResultado deAOutraVez = await SubstituirAsync(calculo, 'a');

        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        (await LerAsync(leitura, deA.Id)).Situacao.Should().Be(SituacaoDoDocumentoDoResultado.Substituido);
        (await LerAsync(leitura, deB.Id)).Situacao.Should().Be(SituacaoDoDocumentoDoResultado.Descartado);
        (await VigenteAsync(leitura, calculo))!.Id.Should().Be(deAOutraVez.Id).And.NotBe(deA.Id);
    }

    [Fact(DisplayName = "O documento de uma chamada só é achado pela chamada e pelo item dele, e o de um cálculo não é achado por chamada")]
    public async Task Obter_DocumentoDeChamadaEDeCalculo_CadaConsultaSoAchaODaSuaOrigem()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        CalculoDaClassificacao calculo = await DocumentosDoResultadoDeTeste.CalcularAsync(cenario, contexto, await cenario.InscreverAsync(contexto, 6));
        DocumentoDoResultado doCalculo = await PedirAsync(contexto, calculo, 'c');
        Guid chamada = Guid.CreateVersion7();
        DocumentoDoResultado daChamada = await PedirDaChamadaAsync(contexto, calculo, chamada);
        DocumentosDoResultadoRepository documentos = new(contexto);
        (Guid processo, string item) = (calculo.ProcessoSeletivoId, calculo.ItemDoEdital);

        (await documentos.ObterDaChamadaAsync(processo, chamada, item, daChamada.Id))!.Id.Should().Be(daChamada.Id);
        (await documentos.ObterDaChamadaAsync(processo, chamada, item, doCalculo.Id)).Should().BeNull();
        (await documentos.ObterDaChamadaAsync(processo, Guid.CreateVersion7(), item, daChamada.Id)).Should().BeNull();
        (await documentos.ObterDaChamadaAsync(processo, chamada, "outro-item", daChamada.Id)).Should().BeNull();
        (await documentos.ObterDeCalculoDoItemAsync(processo, item, daChamada.Id)).Should().BeNull();
    }

    // A chamada é de outro módulo, e o documento guarda só o identificador dela.
    private static async Task<DocumentoDoResultado> PedirDaChamadaAsync(
        UniPlusDbContext contexto, CalculoDaClassificacao calculo, Guid chamadaId)
    {
        DocumentoDoResultado documento = DocumentoDoResultado.Pedir(DocumentosDoResultadoDeTeste.ItemDe(calculo),
            new ChamadaDeOrigem(chamadaId), calculo.VersaoConfiguracaoId, new string('d', 64),
            new("conta-ficticia", "Servidora de Teste", DocumentosDoResultadoDeTeste.PedidoEm),
            DocumentosDoResultadoDeTeste.PedidoEm.AddMinutes(10), DocumentosDoResultadoDeTeste.Assinantes);
        new DocumentosDoResultadoRepository(contexto).Adicionar(documento);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
        return documento;
    }

    [Fact(DisplayName = "A lista de outro processo não aparece na consulta do documento que vale")]
    public async Task ObterVigente_DeOutraLista_NaoDevolve()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        CenarioDoCalculoDaClassificacao outro = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        CalculoDaClassificacao calculo = await DocumentosDoResultadoDeTeste.CalcularAsync(cenario, contexto, await cenario.InscreverAsync(contexto, 6));
        CalculoDaClassificacao doOutro = await DocumentosDoResultadoDeTeste.CalcularAsync(outro, contexto, await outro.InscreverAsync(contexto, 6));
        await PedirAsync(contexto, calculo, 'c');

        (await VigenteAsync(contexto, doOutro)).Should().BeNull();
    }

    [Fact(DisplayName = "O documento de um cálculo só é lido pelo processo e pelo item dele, com os arquivos e os assinantes")]
    public async Task ObterDeCalculoDoItem_SoDoProcessoEDoItem()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid[] pessoas = await cenario.InscreverAsync(contexto, 6);
        CalculoDaClassificacao calculo = await DocumentosDoResultadoDeTeste.CalcularAsync(cenario, contexto, pessoas);
        DocumentoDoResultado gravado = await DocumentosDoResultadoDeTeste.GravarAsync(
            contexto, calculo, 'c', SituacaoDoDocumentoDoResultado.Pronto, pessoas);
        DocumentosDoResultadoRepository documentos = new(contexto);
        (Guid processoId, string item) = (calculo.ProcessoSeletivoId, calculo.ItemDoEdital);

        DocumentoDoResultado lido = (await documentos.ObterDeCalculoDoItemAsync(processoId, item, gravado.Id))!;

        (lido.Id, lido.Arquivos.Count, lido.Assinantes.Count).Should().Be((gravado.Id, 4, 2));
        (await documentos.ObterDeCalculoDoItemAsync(processoId, $"{item}|OUTRO", gravado.Id)).Should().BeNull();
        (await documentos.ObterDeCalculoDoItemAsync(Guid.CreateVersion7(), item, gravado.Id)).Should().BeNull();
    }

    [Fact(DisplayName = "O último documento do item no ciclo é o do pedido mais recente, em qualquer situação e com os assinantes")]
    public async Task ObterUltimoDeCalculoNoCiclo_DoPedidoMaisRecente()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        CalculoDaClassificacao calculo = await DocumentosDoResultadoDeTeste.CalcularAsync(cenario, contexto, await cenario.InscreverAsync(contexto, 6));
        DocumentosDoResultadoRepository documentos = new(contexto);
        OcorrenciaDoItemDoEdital item = DocumentosDoResultadoDeTeste.ItemDe(calculo);
        (await documentos.ObterUltimoDeCalculoNoCicloAsync(item)).Should().BeNull();
        await PedirAsync(contexto, calculo, 'c');
        DocumentoDoResultado maisRecente = await PedirEDescartarAsync(contexto, calculo, TimeSpan.FromMinutes(2));
        await PedirEDescartarAsync(contexto, calculo, TimeSpan.FromMinutes(1));

        DocumentoDoResultado ultimo = (await documentos.ObterUltimoDeCalculoNoCicloAsync(item))!;

        (ultimo.Id, ultimo.Situacao, ultimo.Assinantes.Count).Should().Be((maisRecente.Id, SituacaoDoDocumentoDoResultado.Descartado, 2));
        contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    [Theory(DisplayName = "O último documento é procurado só no processo, no item e no ciclo dados")]
    [InlineData(true, "", 0)]
    [InlineData(false, "|OUTRO", 0)]
    [InlineData(false, "", 1)]
    public async Task ObterUltimoDeCalculoNoCiclo_DeOutroLugar_NaoDevolve(bool outroProcesso, string sufixoDoItem, int ciclosDepois)
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        CalculoDaClassificacao calculo = await DocumentosDoResultadoDeTeste.CalcularAsync(cenario, contexto, await cenario.InscreverAsync(contexto, 6));
        await PedirAsync(contexto, calculo, 'c');
        OcorrenciaDoItemDoEdital outra = OcorrenciaDoItemDoEdital.Criar(
            outroProcesso ? Guid.CreateVersion7() : calculo.ProcessoSeletivoId, calculo.ItemDoEdital + sufixoDoItem, calculo.CicloDoItem + ciclosDepois);

        (await new DocumentosDoResultadoRepository(contexto).ObterUltimoDeCalculoNoCicloAsync(outra)).Should().BeNull();
    }

    [Fact(DisplayName = "Obter para alteração trava a linha até o fim da transação, e o identificador desconhecido não devolve nada")]
    public async Task ObterParaAlteracao_NaTransacao_TravaALinha()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        CalculoDaClassificacao calculo = await DocumentosDoResultadoDeTeste.CalcularAsync(cenario, contexto, await cenario.InscreverAsync(contexto, 6));
        DocumentoDoResultado pedido = await PedirAsync(contexto, calculo, 'c');
        DocumentosDoResultadoRepository documentos = new(contexto);
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync();
        (await documentos.ObterParaAlteracaoAsync(Guid.CreateVersion7())).Should().BeNull();
        (await documentos.ObterParaAlteracaoAsync(pedido.Id))!.Id.Should().Be(pedido.Id);

        (await FluentActions.Awaiting(() => TravarSemEsperarAsync(pedido.Id)).Should().ThrowAsync<PostgresException>())
            .Which.SqlState.Should().Be(PostgresErrorCodes.LockNotAvailable);

        await transacao.RollbackAsync();
        await TravarSemEsperarAsync(pedido.Id);
    }

    private static async Task<DocumentoDoResultado?> VigenteAsync(UniPlusDbContext contexto, CalculoDaClassificacao calculo)
    {
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync();
        DocumentoDoResultado? vigente = await new DocumentosDoResultadoRepository(contexto)
            .ObterVigenteDaListaParaAlteracaoAsync(new CalculoDeOrigem(calculo.Id), DocumentosDoResultadoDeTeste.ItemDe(calculo));
        await transacao.CommitAsync();
        contexto.ChangeTracker.Clear();
        return vigente;
    }

    private static Task<DocumentoDoResultado> LerAsync(UniPlusDbContext contexto, Guid documentoId) =>
        contexto.Set<DocumentoDoResultado>().AsNoTracking()
            .Include(documento => documento.Arquivos)
            .Include(documento => documento.Assinantes)
            .AsSplitQuery()
            .SingleAsync(documento => documento.Id == documentoId);

    private async Task<DocumentoDoResultado> SubstituirAsync(CalculoDaClassificacao calculo, char digito)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync();
        DocumentosDoResultadoRepository documentos = new(contexto);
        DocumentoDoResultado vigente = (await documentos
            .ObterVigenteDaListaParaAlteracaoAsync(new CalculoDeOrigem(calculo.Id), DocumentosDoResultadoDeTeste.ItemDe(calculo)))!;
        vigente.EncerrarPorNovaEmissao(DocumentosDoResultadoDeTeste.GeradoEm).Should().BeTrue();
        await contexto.SaveChangesAsync();
        DocumentoDoResultado novo = DocumentosDoResultadoDeTeste.Pedir(calculo, digito);
        documentos.Adicionar(novo);
        await contexto.SaveChangesAsync();
        await transacao.CommitAsync();
        return novo;
    }

    private static async Task<DocumentoDoResultado> PedirAsync(UniPlusDbContext contexto, CalculoDaClassificacao calculo, char digito)
    {
        DocumentoDoResultado documento = DocumentosDoResultadoDeTeste.Pedir(calculo, digito);
        new DocumentosDoResultadoRepository(contexto).Adicionar(documento);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
        return documento;
    }

    private static async Task<DocumentoDoResultado> PedirEDescartarAsync(UniPlusDbContext contexto, CalculoDaClassificacao calculo, TimeSpan depois)
    {
        DocumentoDoResultado documento = DocumentosDoResultadoDeTeste.Pedir(calculo, 'd', depois);
        documento.Descartar().Should().BeTrue();
        new DocumentosDoResultadoRepository(contexto).Adicionar(documento);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
        return documento;
    }

    private async Task<DocumentoDoResultado> ConcluirAsync(Guid documentoId, Guid[] inscricoes)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync();
        DocumentoDoResultado documento = (await new DocumentosDoResultadoRepository(contexto).ObterParaAlteracaoAsync(documentoId))!;
        DocumentosDoResultadoDeTeste.Concluir(contexto, documento, inscricoes).Should().BeTrue();
        await contexto.SaveChangesAsync();
        await transacao.CommitAsync();
        return documento;
    }

    private async Task TravarSemEsperarAsync(Guid documentoId)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT id FROM selecao.documentos_do_resultado WHERE id = @id FOR UPDATE NOWAIT", conexao);
        comando.Parameters.AddWithValue("id", documentoId);
        (await comando.ExecuteScalarAsync()).Should().Be(documentoId);
    }
}
