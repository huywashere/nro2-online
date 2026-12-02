package nro.models.shop_ky_gui;

import java.sql.Connection;
import java.sql.PreparedStatement;
import java.sql.Statement;
import java.util.ArrayList;
import java.util.List;
import nro.models.data.LocalManager;
import org.json.simple.JSONValue;

/**
 *
 * @author By Mr Blue
 * 
 */

public class ConsignShopManager {

    private static ConsignShopManager instance;

    public static ConsignShopManager gI() {
        if (instance == null) {
            instance = new ConsignShopManager();
        }
        return instance;
    }

    public long lastTimeUpdate;

    public String[] tabName = {"Áo Quần", "Găng Tay", "Phụ Kiện", "Linh tinh", ""};

    public List<ConsignItem> listItem = new ArrayList<>();

    public void save() {
        try (Connection con = LocalManager.getConnection()) {
            boolean prevAutoCommit = con.getAutoCommit();
            con.setAutoCommit(false);
            try {
                try (Statement s = con.createStatement()) {
                    s.executeUpdate("DELETE FROM shop_ky_gui");
                }
                String sql = "INSERT INTO `shop_ky_gui`(`id`, `player_id`, `tab`, `item_id`, `gold`, `gem`, `quantity`, `itemOption`, `isUpTop`, `isBuy`) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)";
                try (PreparedStatement ps = con.prepareStatement(sql)) {
                    for (ConsignItem it : this.listItem) {
                        if (it != null) {
                            String opts = JSONValue.toJSONString(it.options);
                            if (opts == null || opts.equals("null")) {
                                opts = "[]";
                            }
                            ps.setInt(1, it.id);
                            ps.setInt(2, it.player_sell);
                            ps.setByte(3, it.tab);
                            ps.setShort(4, it.itemId);
                            ps.setInt(5, it.goldSell);
                            ps.setInt(6, it.gemSell);
                            ps.setInt(7, it.quantity);
                            ps.setString(8, opts);
                            ps.setInt(9, it.isUpTop);
                            ps.setInt(10, it.isBuy ? 1 : 0);
                            ps.addBatch();
                        }
                    }
                    ps.executeBatch();
                }
                con.commit();
            } catch (Exception ex) {
                con.rollback();
                throw ex;
            } finally {
                con.setAutoCommit(prevAutoCommit);
            }
        } catch (Exception e) {
            e.printStackTrace();
        }
    }
}

